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
using Musify.Native.Core.PlayBack.Remote;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed class SessionCoordinator : ISessionRefresh, IDisposable
    {
        readonly SessionState _session;

        readonly IRemoteQueue _remoteQueue;

        readonly INavigationService _navigation;

        readonly IUiDispatcher _uiDispatcher;

        readonly BackgroundWork _background;

        readonly ILoadingScope _loading;

        readonly IErrorReporter _errors;

        readonly PlayBackCoordinator _playBack;

        readonly RemotePlayBack _remotePlayBack;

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

        string? _loadedAccountId;

        volatile bool _isDisposed;

        public SessionCoordinator(
            SessionState session,
            IRemoteQueue remoteQueue,
            INavigationService navigation,
            IUiDispatcher uiDispatcher,
            BackgroundWork background,
            ILoadingScope loading,
            IErrorReporter errors,
            PlayBackCoordinator playBack,
            RemotePlayBack remotePlayBack,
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
            _remotePlayBack = remotePlayBack;
            _player = player;
            _library = library;
            _home = home;
            _search = search;
            _profile = profile;
            _notifications = notifications;
            _music = music;
            _logger = logger;

            _remoteQueue.SessionReset += OnRemoteSessionReset;
            _home.SignInRequested += OnSignInRequested;
            _notifications.PlaylistInvitationAccepted += OnPlaylistInvitationAccepted;
            _navigation.AccountRequested += OnAccountRequested;
            _session.Changed += OnSessionChanged;
            _background.Failed += OnBackgroundFailed;
            _background.Run(ProcessSessionChangesAsync, "Process session changes");
        }

        public event Action? AccountChanged;

        public async Task InitializeAsync(CancellationToken cancellationToken)
        {
            _errors.Clear();

            await _loading.RunAsync(async token =>
            {
                using var pendingHome = _home.ContentLoad.Begin(hasContent: _home.HasHomeContent);
                using var pendingLibrary = _library.ContentLoad.Begin(hasContent: _library.IsContentLoaded);
                await RestoreSessionAsync(token);

                using var lease = _session.Capture(AuthRequirement.Optional, token);
                _loadedAccountId = lease.UserId;

                var searchTask = _search.SearchAsync(lease.Token);
                var genresTask = _search.LoadGenresAsync(lease.Token);
                var queueTask = RestoreRemoteQueueAsync(lease);
                var contentTask = LoadContentAsync(lease, pendingHome, pendingLibrary);
                await Task.WhenAll(searchTask, genresTask, queueTask, contentTask);

                var loadErrors = await contentTask;
                if (loadErrors.Count > 0 && lease.IsCurrent)
                    _errors.Report(new UserMessageException(
                        UiText.SomeSignedInDataNotLoaded,
                        new AggregateException(loadErrors)));
            }, cancellationToken);

            NotifyAccountChanged();
        }

        public Task RefreshAsync(CancellationToken cancellationToken) => InitializeAsync(cancellationToken);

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
                await _playBack.FinishListeningAsync(token);
                await _session.SignOutAsync(token);
                await RefreshUserDataAsync(token);
            }, cancellationToken);

            NotifyAccountChanged();
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _sessionChanges.Writer.TryComplete();
            _profile.InvalidatePendingRequests();
            _home.InvalidatePendingRequests();
            _session.Changed -= OnSessionChanged;
            _background.Failed -= OnBackgroundFailed;
            _remoteQueue.SessionReset -= OnRemoteSessionReset;
            _home.SignInRequested -= OnSignInRequested;
            _notifications.PlaylistInvitationAccepted -= OnPlaylistInvitationAccepted;
            _navigation.AccountRequested -= OnAccountRequested;
        }

        async Task RestoreSessionAsync(CancellationToken cancellationToken)
        {
            if (!_session.IsConfigured || _session.CurrentUser != null || _transition.IsOwnTransition)
                return;

            using var restoring = _transition.Begin(SessionTransition.Restoring);
            await _session.RestoreSessionAsync(cancellationToken);
        }

        async Task<IReadOnlyList<Exception>> LoadContentAsync(
            SessionLease lease,
            IDisposable pendingHome,
            IDisposable pendingLibrary)
        {
            if (lease.UserId == null)
            {
                _home.ClearForAnonymousInitialization();
                pendingHome.Dispose();
            }

            var homeTask = LoadHomeAsync(lease);
            var libraryError = await _library.RefreshAsync(lease);
            pendingLibrary.Dispose();

            var homeErrors = await homeTask;
            pendingHome.Dispose();

            return homeErrors.Append(libraryError).OfType<Exception>().ToArray();
        }

        async Task<IReadOnlyList<Exception?>> LoadHomeAsync(SessionLease lease)
        {
            if (lease.UserId == null)
                return [];

            var request = _home.BeginLoad(lease);
            var mixesTask = _home.LoadMixesAsync(request, lease);
            var listeningTask = _home.LoadListeningDataAsync(request, lease);
            await Task.WhenAll(mixesTask, listeningTask);

            return [await mixesTask, .. await listeningTask];
        }

        async Task RestoreRemoteQueueAsync(SessionLease lease)
        {
            if (lease.UserId == null)
                return;

            try
            {
                var snapshot = await _remoteQueue.RestoreAsync(lease.Token);
                lease.ThrowIfStale();
                _remotePlayBack.ApplySnapshot(snapshot);
                _remotePlayBack.StartPolling(lease.Token);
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

        void NotifyAccountChanged()
        {
            _home.NotifyAccountStateChanged();
            _library.NotifySessionChanged();
            _player.NotifyAccountChanged();
            AccountChanged?.Invoke();
        }

        void OnSignInRequested() => _background.Run(SignInAsync, "Sign in");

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

        void OnRemoteSessionReset()
        {
            _profile.InvalidatePendingRequests();
            _home.InvalidatePendingRequests();
            _search.InvalidateSessionRequests();
        }

        void OnBackgroundFailed(BackgroundFailure failure) =>
            _uiDispatcher.Post(() => _errors.Report(failure.Exception));

        void OnSessionChanged(SessionChange change)
        {
            if (change.Generation != _session.Generation)
                return;

            _profile.InvalidatePendingRequests();
            _home.InvalidatePendingRequests();
            _search.InvalidateSessionRequests();
            if (change.IdentityChanged)
                _playBack.OnIdentityChanged();

            var isOwnTransition = _transition.IsOwnTransition;
            _uiDispatcher.Post(() =>
            {
                if (change.IdentityChanged)
                    _search.ClearViewerState();

                if (change.IdentityChanged && change.PreviousAccountId != null)
                    _navigation.ClearHistory();

                if (change.Generation != _session.Generation)
                    return;

                _music.OnSessionChanged(change);
                _sessionChanges.Writer.TryWrite(new PendingSessionChange(change, isOwnTransition));
            });
        }

        async Task ProcessSessionChangesAsync(CancellationToken cancellationToken)
        {
            await foreach (var pending in _sessionChanges.Reader.ReadAllAsync(cancellationToken))
            {
                if (_isDisposed)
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
