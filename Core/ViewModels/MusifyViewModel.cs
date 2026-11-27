using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Admin;
using Musify.Native.Core.Pages.Albums;
using Musify.Native.Core.Pages.Favorites;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Music;
using Musify.Native.Core.Pages.Notifications;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.State.Session;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Musify.Native.Core.ViewModels
{
    public sealed class MusifyViewModel : ObservableObject, IAsyncDisposable, ILibraryPlayback, ILibraryShell
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly IRemoteQueue _remoteQueue;

        readonly IUiDispatcher _uiDispatcher;

        readonly INavigationService _navigation;

        readonly BackgroundWork _background;

        readonly ILogger<MusifyViewModel> _logger;

        readonly Channel<PendingSessionChange> _sessionChanges = Channel.CreateUnbounded<PendingSessionChange>(
            new UnboundedChannelOptions { SingleReader = true });

        readonly Lock _disposeLock = new Lock();

        bool _hasMoreSearchResults;

        bool _isSigningIn;

        string? _loadedAccountId;

        Task? _disposeTask;

        int _isDisposing;

        int _trackPlayRequest;

        public MusifyViewModel(
            IMusifyApi api,
            IMediaPlayback playback,
            SessionState session,
            LibraryStore libraryStore,
            TrackLibraryService trackLibrary,
            PlaylistLibraryService playlistLibrary,
            AlbumLibraryService albumLibrary,
            IRemoteQueue remoteQueue,
            IUiDispatcher uiDispatcher,
            INavigationService navigation,
            BackgroundWork background,
            TimeProvider timeProvider,
            ILogger<MusifyViewModel> logger,
            ILogger<PlaybackCoordinator> playbackLogger)
        {
            _api = api;
            _session = session;
            _logger = logger;
            _remoteQueue = remoteQueue;
            _uiDispatcher = uiDispatcher;
            _navigation = navigation;
            _background = background;

            Shell = new ShellViewModel(_session, OnErrorChanged, OnLoadingChanged);
            Playback = new PlaybackCoordinator(
                _api,
                playback,
                _session,
                _remoteQueue,
                _uiDispatcher,
                _background,
                RunLoadingAsync,
                SetError,
                ClearError,
                message => Shell.SetErrorMessage(message),
                PlaybackSources,
                CreateQueueTrack,
                OnRemotePlaybackSessionReset,
                timeProvider,
                playbackLogger);
            Player = new PlayerViewModel(Playback);
            Queue = new QueueViewModel(Playback);
            Player.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);
            Queue.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);

            Library = new LibraryViewModel(
                _api,
                _session,
                libraryStore,
                trackLibrary,
                playlistLibrary,
                albumLibrary,
                _uiDispatcher,
                _navigation,
                this,
                this,
                timeProvider);
            Favorites = new FavoritesViewModel(Library);
            Notifications = new NotificationsViewModel(_api, _session);
            Notifications.PlaylistInvitationAccepted += () =>
                _background.Run(RefreshUserDataAsync, "Refresh accepted playlists");
            Music = new MusicLibraryViewModel(Library, _api.Tracks, _session, _background, this, timeProvider);
            Admin = new AdminViewModel(_api, _session, _background, timeProvider, _navigation, Library);
            Albums = new AlbumsViewModel(Library);
            Search = new SearchViewModel(
                _api,
                _session,
                track => Library.CreateTrackViewModel(track),
                Library.CreateAlbumViewModel,
                SetError,
                ClearError);
            Profile = new ProfileViewModel(
                _api,
                _session,
                _navigation,
                track => Library.CreateTrackViewModel(track),
                Library.CreateAlbumViewModel,
                (playlist, count) => Library.CreatePlaylistViewModel(playlist, count),
                (action, showIndicator, token) => Shell.RunAsync(action, showIndicator, token),
                ClearError,
                () => IsLoading,
                UpdateSearchFollowState);
            Search.UserProfileRequested += (_, request) =>
                _background.Run(
                    token => Profile.LoadUserProfileAsync(request.UserId, cancellationToken: token),
                    "Load user profile");
            Results = new SearchResultsViewModel(Search, () => HasError);
            Results.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);

            SearchCommand = new AsyncRelayCommand(SearchAsync, () => !IsLoading);
            LoadMoreCommand = new AsyncRelayCommand(
                LoadMoreAsync,
                () => !IsLoading && _hasMoreSearchResults);
            RefreshCommand = new AsyncRelayCommand(
                () => RefreshAsync(_background.ApplicationLifetime),
                () => !IsLoading);
            SignInCommand = new AsyncRelayCommand(
                () => SignInAsync(_background.ApplicationLifetime),
                () => !IsLoading && CanSignIn);
            SignOutCommand = new AsyncRelayCommand(
                () => SignOutAsync(_background.ApplicationLifetime),
                () => !IsLoading && _session.IsConfigured);
            ExploreCommand = new RelayCommand(() => _navigation.Navigate(NativeRoute.Explore, recordHistory: true));
            Home = new HomeViewModel(
                _api,
                track => Library.CreateTrackViewModel(track),
                Library,
                Playback.PlayTracksAsync,
                Playback.StartRemotePlaybackAsync,
                _remoteQueue.IsRemoteSession,
                _session,
                SignInCommand,
                ExploreCommand);

            Library.PlaylistsChanged += OnLibraryPlaylistsChanged;
            OnLibraryPlaylistsChanged();
            _session.Changed += OnSessionChanged;
            _background.Failed += OnBackgroundFailed;
            _background.Run(ProcessSessionChangesAsync, "Process session changes");
            ExploreTracks.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasExploreTracks));
        }

        public BackgroundWork Background => _background;

        public PlaybackCoordinator Playback { get; }

        public LibraryViewModel Library { get; }

        public HomeViewModel Home { get; }

        public BatchedObservableCollection<TrackViewModel> ExploreTracks { get; } = [];

        public FavoritesViewModel Favorites { get; }

        public MusicLibraryViewModel Music { get; }

        public AdminViewModel Admin { get; }

        public AlbumsViewModel Albums { get; }

        public PlayerViewModel Player { get; }

        public QueueViewModel Queue { get; }

        public string DisplayName => _session.CurrentUser?.Name ?? string.Empty;

        public string Initials => string.Concat(
            DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(part => char.ToUpperInvariant(part[0])));

        public string SearchText
        {
            get => Search.Query;
            set
            {
                Search.Query = value;
                OnPropertyChanged();
            }
        }

        public ShellViewModel Shell { get; }

        public string ErrorMessage => Shell.ErrorMessage;

        public bool HasError => Shell.HasError;

        public bool IsLoading => Shell.IsLoading;

        public bool IsBusy => Shell.IsBusy;

        public bool ShowsLoadingIndicator => Shell.ShowsLoadingIndicator;

        public bool HasExploreTracks => ExploreTracks.Count > 0;

        public bool IsSignedIn => _session.CurrentUser != null;

        // Only decides what the app shows; the API authorizes every administration request on its own.
        public bool IsAdministrator => _session.CurrentUser?.IsAdministrator == true;

        public bool ShowsPlaylistLinks => IsSignedIn && Library.HasPlaylists;

        public string? CurrentAccountId => _session.AccountId;

        public bool IsAuthenticated => IsSignedIn;

        public bool CanLike => IsSignedIn;

        public bool CanSignIn => _session.IsConfigured;

        public string AccountName => _session.CurrentUser?.Name ?? (_session.IsConfigured ? "Not signed in" : "Sign in unavailable");

        public SearchViewModel Search { get; }

        public SearchResultsViewModel Results { get; }

        public ProfileViewModel Profile { get; }

        public NotificationsViewModel Notifications { get; }

        public ObservableCollection<TrackViewModel> SearchResults => Search.Tracks;

        public AsyncRelayCommand SearchCommand { get; }

        public AsyncRelayCommand LoadMoreCommand { get; }

        public AsyncRelayCommand RefreshCommand { get; }

        public AsyncRelayCommand SignInCommand { get; }

        public AsyncRelayCommand SignOutCommand { get; }

        public RelayCommand ExploreCommand { get; }

        public async Task InitializeAsync(CancellationToken cancellationToken)
        {

            ClearError();
            var privateDataLoadErrors = new List<Exception>();
            HomeLoadRequest? homeLoadRequest = null;

            await RunPageLoadingAsync(async token =>
            {
                if (_session.IsConfigured && _session.CurrentUser == null && !Volatile.Read(ref _isSigningIn))
                {
                    Volatile.Write(ref _isSigningIn, true);
                    try
                    {
                        await _session.RestoreSessionAsync(token);
                    }
                    finally
                    {
                        Volatile.Write(ref _isSigningIn, false);
                    }
                }

                using var lease = _session.Capture(requireSignedIn: false, token);
                var currentUser = lease.User;

                if (currentUser != null)
                {
                    _loadedAccountId = currentUser.Id;
                    homeLoadRequest = Home.BeginLoad(lease);
                    if (_remoteQueue.IsRemoteSession)
                    {
                        try
                        {
                            var snapshot = await _remoteQueue.RestoreAsync(lease.Token);
                            lease.ThrowIfStale();
                            Playback.ApplyRemoteSnapshot(snapshot);
                            Playback.StartRemotePolling(lease.Token);
                        }
                        catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception exception)
                        {
                            _logger.LogError(exception, "Remote queue could not be restored.");
                            SetError(exception);
                        }
                    }

                    var libraryError = await Library.RefreshAsync(lease);
                    if (libraryError != null)
                        privateDataLoadErrors.Add(libraryError);

                    if (!lease.IsCurrent)
                        return;

                    var mixesError = await Home.LoadMixesAsync(homeLoadRequest.Value, lease);
                    if (!lease.IsCurrent)
                        return;

                    if (mixesError != null)
                        privateDataLoadErrors.Add(mixesError);
                }
                else
                {
                    _loadedAccountId = null;
                    Home.ClearForAnonymousInitialization();
                    var libraryError = await Library.RefreshAsync(lease);
                    if (libraryError != null)
                        privateDataLoadErrors.Add(libraryError);
                }

                await Search.LoadGenresAsync(lease.Token);
                await Search.SearchAsync(lease.Token);
                ExploreTracks.ReplaceAll(Search.Tracks);
                _hasMoreSearchResults = Search.HasMoreTracks;
                LoadMoreCommand.NotifyCanExecuteChanged();

                if (homeLoadRequest != null && lease.UserId != null && lease.IsCurrent)
                {
                    privateDataLoadErrors.AddRange(await Home.LoadListeningDataAsync(homeLoadRequest.Value, lease));
                }

                if (privateDataLoadErrors.Count > 0)
                    SetError(new AggregateException("Some signed-in data could not be loaded.", privateDataLoadErrors));
            }, cancellationToken);

            NotifyAccountProperties();
        }

        public Task RefreshAsync(CancellationToken cancellationToken) => InitializeAsync(cancellationToken);

        public async Task SearchAsync()
        {

            ClearError();
            await RunLoadingAsync(async token =>
            {
                await Search.SearchAsync(token);
                ExploreTracks.ReplaceAll(Search.Tracks);
                _hasMoreSearchResults = Search.HasMoreTracks;
                LoadMoreCommand.NotifyCanExecuteChanged();
            }, cancellationToken: _background.ApplicationLifetime);
        }

        public async Task LoadMoreAsync(CancellationToken cancellationToken)
        {

            ClearError();
            await Search.LoadMoreTracksAsync(cancellationToken);
            ExploreTracks.ReplaceAll(Search.Tracks);
            _hasMoreSearchResults = Search.HasMoreTracks;
            LoadMoreCommand.NotifyCanExecuteChanged();
        }

        public async Task RefreshUserDataAsync(CancellationToken cancellationToken)
        {
            if (_session.CurrentUser == null)
            {
                Home.ClearForViewerChange();
                using var anonymousLease = _session.Capture(requireSignedIn: false, cancellationToken);
                await Library.RefreshAsync(anonymousLease);
                NotifyAccountProperties();
                return;
            }

            await RunPageLoadingAsync(async token =>
            {
                using var lease = _session.Capture(requireSignedIn: true, token);
                _loadedAccountId = lease.UserId;
                var error = await Library.RefreshAsync(lease);
                if (error != null)
                    throw error;
            }, cancellationToken);

            NotifyAccountProperties();
        }

        public async Task SignInAsync(CancellationToken cancellationToken)
        {
            if (!_session.IsConfigured)
                return;

            ClearError();
            await RunPageLoadingAsync(async token =>
            {
                Volatile.Write(ref _isSigningIn, true);
                try
                {
                    await _session.SignInAsync(token);

                    var user = _session.CurrentUser;

                    if (user != null)
                    {
                        if (_loadedAccountId != null && _loadedAccountId != user.Id)
                            await ClearPrivateSessionAsync();

                        await InitializeAsync(token);
                    }
                }
                finally
                {
                    Volatile.Write(ref _isSigningIn, false);
                }
            }, cancellationToken);

            NotifyAccountProperties();
        }

        public async Task SignOutAsync(CancellationToken cancellationToken)
        {
            if (!_session.IsConfigured)
                return;

            await RunPageLoadingAsync(async token =>
            {
                await Playback.FlushListenProgressAsync();
                await Playback.ResetListenTrackingAsync();
                await _session.SignOutAsync(token);
                await RefreshUserDataAsync(token);
            }, cancellationToken);

            NotifyAccountProperties();
        }

        public async Task PlayCollectionAsync(CollectionViewModel collection, CancellationToken cancellationToken)
        {
            if (Playback.HasRemoteQueue
                && IsSignedIn
                && PlaybackCoordinator.TryGetPlaybackContext(collection, out var context))
            {
                await Playback.StartRemotePlaybackAsync(context, new BeginningPlaybackStart());
                return;
            }

            await Library.OpenCollectionAsync(collection, cancellationToken);
            await Playback.PlayTracksAsync(collection.Tracks.ToList());
        }

        public ValueTask DisposeAsync()
        {
            Task disposeTask;
            lock (_disposeLock)
                disposeTask = _disposeTask ??= DisposeCoreAsync();

            return new ValueTask(disposeTask);
        }

        async Task DisposeCoreAsync()
        {
            Interlocked.Exchange(ref _isDisposing, 1);
            _sessionChanges.Writer.TryComplete();
            Profile.InvalidatePendingRequests();
            Home.InvalidatePendingRequests();
            _session.Changed -= OnSessionChanged;
            _background.Failed -= OnBackgroundFailed;
            Library.PlaylistsChanged -= OnLibraryPlaylistsChanged;
            Favorites.Dispose();
            Music.Dispose();
            Results.Dispose();
            Library.Dispose();
            await Playback.DisposeAsync();
        }

        public async Task PlayTrackAsync(TrackViewModel track)
        {
            var request = Interlocked.Increment(ref _trackPlayRequest);
            var generation = _session.Generation;
            if (track.CanPlay && IsSignedIn && !_remoteQueue.IsRemoteSession && Music.RequiresFullPlaybackSource
                && Music.DisplayedTracks.Contains(track))
            {
                await Library.LoadAllOwnedTracksAsync(_background.ApplicationLifetime);
                if (request != Volatile.Read(ref _trackPlayRequest) || generation != _session.Generation)
                    return;

                track = Library.MyTracks.FirstOrDefault(item => item.Id == track.Id) ?? track;
            }

            await Playback.PlayTrackAsync(track);
        }

        public Task SelectQueueEntryAsync(Guid queueEntryId) => Playback.SelectRemoteQueueEntryAsync(queueEntryId);

        public bool CanControlPlayback => Playback.CanControlPlayback;

        IEnumerable<IEnumerable<TrackViewModel>> PlaybackSources()
        {
            yield return Search.Tracks;
            yield return ExploreTracks;
            yield return Home.RecentTracks;
            yield return Library.FavoriteTracks;
            yield return Library.MyTracks;
            yield return Music.DisplayedTracks;
            if (Library.SelectedCollection != null)
                yield return Library.SelectedCollection.Tracks;
        }

        TrackViewModel CreateQueueTrack(PlaybackQueueEntry entry, PlaybackTrack track) =>
            Library.CreateQueueTrackViewModel(
                new Track(
                    track.Id,
                    track.Title,
                    track.Artist,
                    TrackAudioStatus.Completed,
                    track.DurationSeconds,
                    0,
                    DateTime.UnixEpoch,
                    DateTime.UnixEpoch,
                    track.ArtistUserId ?? string.Empty,
                    [],
                    false),
                entry.Id);

        void OnRemotePlaybackSessionReset()
        {
            Profile.InvalidatePendingRequests();
            Home.InvalidatePendingRequests();
            Search.InvalidateSessionRequests();
        }

        void UpdateSearchFollowState(string userId, bool isFollowing)
        {
            for (var index = 0; index < Search.Users.Count; index++)
                if (Search.Users[index].Id == userId)
                    Search.Users[index] = Search.Users[index] with { IsFollowedByViewer = isFollowing };
        }

        void OnLibraryPlaylistsChanged()
        {
            Home.SetHomePlaylists(Library.Playlists.Take(3));
            OnPropertyChanged(nameof(ShowsPlaylistLinks));
        }

        void OnSessionChanged(SessionChange change)
        {
            if (change.Generation != _session.Generation)
                return;

            Profile.InvalidatePendingRequests();
            Home.InvalidatePendingRequests();
            Search.InvalidateSessionRequests();
            if (change.IdentityChanged)
            {
                Search.ClearViewerState();
                Playback.OnIdentityChanged();
            }

            var signInFlow = Volatile.Read(ref _isSigningIn);
            _uiDispatcher.Post(() =>
            {
                if (change.Generation == _session.Generation)
                {
                    Music.OnSessionChanged(change);
                    _sessionChanges.Writer.TryWrite(new PendingSessionChange(change, signInFlow));
                }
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
                    await HandleSessionChangedAsync(pending.Change, pending.SignInFlow, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Session change {Generation} could not be handled.", pending.Change.Generation);
                    SetError(exception);
                }
            }
        }

        async Task HandleSessionChangedAsync(SessionChange change, bool signInFlow, CancellationToken cancellationToken)
        {
            Profile.NotifySessionChanged();
            NotifyAccountProperties();
            if (signInFlow || !change.IdentityChanged)
                return;

            if (change.AccountId == null)
                await ClearPrivateSessionAsync();
            else if (_loadedAccountId != change.AccountId)
                await ResetForAccountChangeAsync(cancellationToken);
            else if (_loadedAccountId == null)
                await InitializeAsync(cancellationToken);
        }

        async Task ResetForAccountChangeAsync(CancellationToken cancellationToken)
        {
            await ClearPrivateSessionAsync();

            if (_session.CurrentUser != null)
                await InitializeAsync(cancellationToken);
        }

        async Task ClearPrivateSessionAsync()
        {
            Profile.InvalidatePendingRequests();
            Home.InvalidatePendingRequests();
            await Playback.ResetPrivateStateAsync();
            _loadedAccountId = null;
            Search.ClearViewerState();
            Library.ApplyCurrentSnapshot();
            Home.ClearForViewerChange();
            Profile.ClearForViewerChange();
            Notifications.Reset();
        }

        Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            Shell.RunAsync(action, cancellationToken);

        Task RunPageLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            Shell.RunAsync(action, showIndicator: true, cancellationToken);

        Task ILibraryShell.RunPageLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            RunPageLoadingAsync(action, cancellationToken);

        Task ILibraryShell.RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            RunLoadingAsync(action, cancellationToken);

        void ILibraryShell.SetError(Exception exception) => SetError(exception);

        void ILibraryShell.ClearError() => ClearError();

        string? ILibraryShell.ArtistForOwner(string ownerId)
        {
            if (Profile.ProfileUser != null && Profile.ProfileUser.Id == ownerId)
                return Profile.ProfileUser.Name;

            return _session.CurrentUser?.Id == ownerId ? AccountName : null;
        }

        void OnErrorChanged()
        {
            OnPropertyChanged(nameof(ErrorMessage));
            OnPropertyChanged(nameof(HasError));
            Library.NotifyErrorChanged();
        }

        void OnLoadingChanged()
        {
            OnPropertyChanged(nameof(IsLoading));
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(ShowsLoadingIndicator));
            SearchCommand.NotifyCanExecuteChanged();
            LoadMoreCommand.NotifyCanExecuteChanged();
            RefreshCommand.NotifyCanExecuteChanged();
            SignInCommand.NotifyCanExecuteChanged();
            SignOutCommand.NotifyCanExecuteChanged();
            Library.NotifyApplicationLoadingChanged();
            Profile.NotifyApplicationLoadingChanged();
        }

        void EnsureSignedIn()
        {
            if (_session.CurrentUser == null || _session.AccountId != _loadedAccountId)
                throw new InvalidOperationException("Sign in to use this feature.");
        }

        void NotifyAccountProperties()
        {
            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(Initials));
            Home.NotifyAccountStateChanged();
            Library.NotifySessionChanged();
            OnPropertyChanged(nameof(IsSignedIn));
            OnPropertyChanged(nameof(IsAdministrator));
            OnPropertyChanged(nameof(ShowsPlaylistLinks));
            OnPropertyChanged(nameof(CurrentAccountId));
            OnPropertyChanged(nameof(IsAuthenticated));
            OnPropertyChanged(nameof(CanLike));
            OnPropertyChanged(nameof(AccountName));
            OnPropertyChanged(nameof(CanSignIn));
            Player.NotifyAccountChanged();
        }

        public async Task PlayFavoritesAsync()
        {
            if (Playback.HasRemoteQueue && IsSignedIn)
                await Playback.StartRemotePlaybackAsync(new FavoritesPlaybackContext(), new BeginningPlaybackStart());
            else
                await Playback.PlayTracksAsync(Library.FavoriteTracks.ToArray());
        }

        static async Task<IReadOnlyList<T>> FetchAllPagesAsync<T>(Func<int, Task<Page<T>>> fetch)
        {
            var items = new List<T>();
            var pageNumber = 1;
            for (var pageCount = 0; pageCount < 1000; pageCount++)
            {
                var page = await fetch(pageNumber);
                if (page.PageNumber != pageNumber)
                    throw new InvalidDataException("The Musify API returned a mismatched page number.");

                if (page.HasNextPage && page.Items.Count == 0)
                    throw new InvalidDataException("The Musify API returned an empty page that claims to have more results.");

                items.AddRange(page.Items);
                if (!page.HasNextPage)
                    return items;

                pageNumber++;
            }

            throw new InvalidDataException("The Musify API returned more than 1000 pages.");
        }

        void OnBackgroundFailed(BackgroundFailure failure) => SetError(failure.Exception);

        void ClearError() => Shell.ClearError();

        void SetError(Exception exception) => Shell.SetError(exception);

        sealed record PendingSessionChange(SessionChange Change, bool SignInFlow);
    }
}
