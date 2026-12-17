using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Music;
using Musify.Native.Core.Pages.Notifications;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Shell
{
    // Brings every page in line with the signed-in account: it loads the account's data, signs in and out, and reacts
    // when the account changes behind the app's back.
    public sealed class SessionCoordinator : IAsyncDisposable
    {
        readonly SessionState _session;

        readonly IRemoteQueue _remoteQueue;

        readonly INavigationService _navigation;

        readonly IUiDispatcher _uiDispatcher;

        readonly BackgroundWork _background;

        readonly ILoadingScope _loading;

        readonly IErrorReporter _errors;

        readonly PlayBackCoordinator _playBack;

        readonly PlayerViewModel _player;

        readonly LibraryViewModel _library;

        readonly HomeViewModel _home;

        readonly SearchViewModel _search;

        readonly ViewedProfileViewModel _profile;

        readonly NotificationsViewModel _notifications;

        readonly MusicLibraryViewModel _music;

        readonly ILogger<SessionCoordinator> _logger;

        readonly SessionTransitionTracker _transition = new SessionTransitionTracker();

        readonly Channel<PendingSessionChange> _sessionChanges = Channel.CreateUnbounded<PendingSessionChange>(
            new UnboundedChannelOptions { SingleReader = true });

        readonly Lock _disposeLock = new Lock();

        string? _loadedAccountId;

        Task? _disposeTask;

        int _isDisposing;

        public SessionCoordinator(
            SessionState session,
            IRemoteQueue remoteQueue,
            INavigationService navigation,
            IUiDispatcher uiDispatcher,
            BackgroundWork background,
            ILoadingScope loading,
            IErrorReporter errors,
            PlayBackCoordinator playBack,
            PlayerViewModel player,
            LibraryViewModel library,
            HomeViewModel home,
            SearchViewModel search,
            ViewedProfileViewModel profile,
            NotificationsViewModel notifications,
            MusicLibraryViewModel music,
            ILogger<SessionCoordinator> logger)
        {
            _session = session;
            _remoteQueue = remoteQueue;
            _navigation = navigation;
            _uiDispatcher = uiDispatcher;
            _background = background;
            _loading = loading;
            _errors = errors;
            _playBack = playBack;
            _player = player;
            _library = library;
            _home = home;
            _search = search;
            _profile = profile;
            _notifications = notifications;
            _music = music;
            _logger = logger;

            _playBack.RemoteSessionReset += OnRemoteSessionReset;
            _home.SignInRequested += OnSignInRequested;
            _notifications.PlaylistInvitationAccepted += OnPlaylistInvitationAccepted;
            _search.UserProfileRequested += OnUserProfileRequested;
            _navigation.AccountRequested += OnAccountRequested;
            _session.Changed += OnSessionChanged;
            _background.Failed += OnBackgroundFailed;
            _background.Run(ProcessSessionChangesAsync, "Process session changes");
        }

        // Raised after the account's data was loaded or the account changed, so the views show the new account.
        public event Action? AccountChanged;

        public async Task InitializeAsync(CancellationToken cancellationToken)
        {
            _errors.Clear();
            var privateDataLoadErrors = new List<Exception>();
            HomeLoadRequest? homeLoadRequest = null;

            await _loading.RunAsync(async token =>
            {
                using var pendingHome = _home.ContentLoad.Begin(hasContent: _home.HasHomeContent);
                using var pendingLibrary = _library.ContentLoad.Begin(hasContent: _library.IsContentLoaded);

                if (_session.IsConfigured && _session.CurrentUser == null && !_transition.IsOwnTransition)
                {
                    using var restoring = _transition.Begin(SessionTransition.Restoring);
                    await _session.RestoreSessionAsync(token);
                }

                using var lease = _session.Capture(AuthRequirement.Optional, token);
                var currentUser = lease.User;

                if (currentUser != null)
                {
                    _loadedAccountId = currentUser.Id;
                    homeLoadRequest = _home.BeginLoad(lease);
                    await RestoreRemoteQueueAsync(lease);

                    var libraryError = await _library.RefreshAsync(lease);
                    if (libraryError != null)
                        privateDataLoadErrors.Add(libraryError);

                    if (!lease.IsCurrent)
                        return;

                    var mixesError = await _home.LoadMixesAsync(homeLoadRequest.Value, lease);
                    if (!lease.IsCurrent)
                        return;

                    if (mixesError != null)
                        privateDataLoadErrors.Add(mixesError);
                }
                else
                {
                    _loadedAccountId = null;
                    _home.ClearForAnonymousInitialization();
                    pendingHome.Dispose();
                    var libraryError = await _library.RefreshAsync(lease);
                    if (libraryError != null)
                        privateDataLoadErrors.Add(libraryError);
                }

                pendingLibrary.Dispose();
                await _search.LoadGenresAsync(lease.Token);
                await _search.SearchAsync(lease.Token);

                if (homeLoadRequest != null && lease.UserId != null && lease.IsCurrent)
                    privateDataLoadErrors.AddRange(await _home.LoadListeningDataAsync(homeLoadRequest.Value, lease));

                if (privateDataLoadErrors.Count > 0)
                    _errors.Report(new UserMessageException(
                        UiText.SomeSignedInDataNotLoaded,
                        new AggregateException(privateDataLoadErrors)));
            }, cancellationToken);

            NotifyAccountChanged();
        }

        public async Task RefreshUserDataAsync(CancellationToken cancellationToken)
        {
            if (_session.CurrentUser == null)
            {
                _home.ClearForViewerChange();
                using var anonymousLease = _session.Capture(AuthRequirement.Optional, cancellationToken);
                await _library.RefreshAsync(anonymousLease);
                NotifyAccountChanged();
                return;
            }

            await _loading.RunAsync(async token =>
            {
                using var lease = _session.Capture(AuthRequirement.Required, token);
                _loadedAccountId = lease.UserId;
                var error = await _library.RefreshAsync(lease);
                if (error != null)
                    throw error;
            }, cancellationToken);

            NotifyAccountChanged();
        }

        public async Task SignInAsync(CancellationToken cancellationToken)
        {
            if (!_session.IsConfigured)
                return;

            _errors.Clear();
            await _loading.RunAsync(async token =>
            {
                using var signingIn = _transition.Begin(SessionTransition.SigningIn);
                await _session.SignInAsync(token);

                var user = _session.CurrentUser;
                if (user == null)
                    return;

                if (_loadedAccountId != null && _loadedAccountId != user.Id)
                    await ClearPrivateSessionAsync(token);

                await InitializeAsync(token);
            }, cancellationToken);

            NotifyAccountChanged();
        }

        public async Task SignOutAsync(CancellationToken cancellationToken)
        {
            if (!_session.IsConfigured)
                return;

            await _loading.RunAsync(async token =>
            {
                await _playBack.FlushListenProgressAsync(token);
                await _playBack.ResetListenTrackingAsync(token);
                await _session.SignOutAsync(token);
                await RefreshUserDataAsync(token);
            }, cancellationToken);

            NotifyAccountChanged();
        }

        public ValueTask DisposeAsync()
        {
            Task disposeTask;
            lock (_disposeLock)
                disposeTask = _disposeTask ??= DisposeCoreAsync();

            return new ValueTask(disposeTask);
        }

        async Task RestoreRemoteQueueAsync(SessionLease lease)
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            try
            {
                var snapshot = await _remoteQueue.RestoreAsync(lease.Token);
                lease.ThrowIfStale();
                _playBack.ApplyRemoteSnapshot(snapshot);
                _playBack.StartRemotePolling(lease.Token);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Remote queue could not be restored.");
                _errors.Report(exception);
            }
        }

        Task DisposeCoreAsync()
        {
            Interlocked.Exchange(ref _isDisposing, 1);
            _sessionChanges.Writer.TryComplete();
            _profile.InvalidatePendingRequests();
            _home.InvalidatePendingRequests();
            _session.Changed -= OnSessionChanged;
            _background.Failed -= OnBackgroundFailed;
            _playBack.RemoteSessionReset -= OnRemoteSessionReset;
            _home.SignInRequested -= OnSignInRequested;
            _notifications.PlaylistInvitationAccepted -= OnPlaylistInvitationAccepted;
            _search.UserProfileRequested -= OnUserProfileRequested;
            _navigation.AccountRequested -= OnAccountRequested;

            return Task.CompletedTask;
        }

        void NotifyAccountChanged()
        {
            _home.NotifyAccountStateChanged();
            _library.NotifySessionChanged();
            _player.NotifyAccountChanged();
            AccountChanged?.Invoke();
        }

        void OnSignInRequested() => _background.Run(SignInAsync, "Sign in");

        // The account opens the signed-in profile, or starts the sign-in when nobody is signed in.
        void OnAccountRequested()
        {
            var accountId = _session.AccountId;
            if (accountId != null)
            {
                _background.Run(token => _profile.LoadUserProfileAsync(accountId, token), "Load user profile");
                return;
            }

            if (!_loading.IsLoading)
                _background.Run(SignInAsync, "Sign in");
        }

        void OnPlaylistInvitationAccepted() => _background.Run(RefreshUserDataAsync, "Refresh accepted playlists");

        void OnUserProfileRequested(object? sender, UserProfileRequestEventArgs request) =>
            _background.Run(
                token => _profile.LoadUserProfileAsync(request.UserId, token),
                "Load user profile");

        void OnRemoteSessionReset()
        {
            _profile.InvalidatePendingRequests();
            _home.InvalidatePendingRequests();
            _search.InvalidateSessionRequests();
        }

        void OnBackgroundFailed(BackgroundFailure failure) => _errors.Report(failure.Exception);

        void OnSessionChanged(SessionChange change)
        {
            if (change.Generation != _session.Generation)
                return;

            _profile.InvalidatePendingRequests();
            _home.InvalidatePendingRequests();
            _search.InvalidateSessionRequests();
            if (change.IdentityChanged)
            {
                _search.ClearViewerState();
                _playBack.OnIdentityChanged();
            }

            var isOwnTransition = _transition.IsOwnTransition;
            _uiDispatcher.Post(() =>
            {
                if (change.Generation != _session.Generation)
                    return;

                _music.OnSessionChanged(change);
                _sessionChanges.Writer.TryWrite(new PendingSessionChange(change, isOwnTransition));
            });
        }

        // Session changes are handled one at a time, in the order they were raised, on this loop.
        async Task ProcessSessionChangesAsync(CancellationToken cancellationToken)
        {
            await foreach (var pending in _sessionChanges.Reader.ReadAllAsync(cancellationToken))
            {
                if (Volatile.Read(ref _isDisposing) == 1)
                    break;

                if (pending.Change.Generation != _session.Generation)
                    continue;

                try
                {
                    await HandleSessionChangedAsync(pending, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Session change {Generation} could not be handled.", pending.Change.Generation);
                    _errors.Report(exception);
                }
            }
        }

        async Task HandleSessionChangedAsync(PendingSessionChange pending, CancellationToken cancellationToken)
        {
            var change = pending.Change;

            _profile.NotifySessionChanged();
            NotifyAccountChanged();

            // The restore or sign-in that caused this change loads the account's data itself.
            if (pending.IsOwnTransition || !change.IdentityChanged)
                return;

            if (change.AccountId == null)
                await ClearPrivateSessionAsync(cancellationToken);
            else if (_loadedAccountId != change.AccountId)
                await ResetForAccountChangeAsync(cancellationToken);
            else if (_loadedAccountId == null)
                await InitializeAsync(cancellationToken);
        }

        async Task ResetForAccountChangeAsync(CancellationToken cancellationToken)
        {
            await ClearPrivateSessionAsync(cancellationToken);

            if (_session.CurrentUser != null)
                await InitializeAsync(cancellationToken);
        }

        async Task ClearPrivateSessionAsync(CancellationToken cancellationToken)
        {
            _profile.InvalidatePendingRequests();
            _home.InvalidatePendingRequests();
            await _playBack.ResetPrivateStateAsync(cancellationToken);
            _loadedAccountId = null;
            _search.ClearViewerState();
            _library.ApplyCurrentSnapshot();
            _home.ClearForViewerChange();
            _profile.ClearForViewerChange();
            _notifications.Reset();
        }

        sealed record PendingSessionChange(SessionChange Change, bool IsOwnTransition);
    }
}
