using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Api;
using Musify.Native.Core.Features.Albums;
using Musify.Native.Core.Features.Favorites;
using Musify.Native.Core.Features.Home;
using Musify.Native.Core.Features.Library;
using Musify.Native.Core.Features.Music;
using Musify.Native.Core.Features.Player;
using Musify.Native.Core.Features.Profile;
using Musify.Native.Core.Features.Queue;
using Musify.Native.Core.Features.Search;
using Musify.Native.Core.Features.Shell;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.State.Session;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Musify.Native.Core.ViewModels
{
    public sealed class MusifyViewModel : ObservableObject, IAsyncDisposable
    {
        readonly MusifyApiClient? _api;

        readonly SessionState _session;

        readonly RemoteQueueClient? _remoteQueue;

        readonly IUiDispatcher _uiDispatcher;

        readonly INavigationService _navigation;

        bool _hasMoreSearchResults;

        bool _isSigningIn;

        string? _loadedAccountId;

        Task? _disposeTask;

        readonly object _disposeLock = new object();

        public MusifyViewModel(
            MusifyApiClient? api,
            IMediaPlayback playback,
            SessionState session,
            LibraryStore libraryStore,
            TrackLibraryService trackLibrary,
            PlaylistLibraryService playlistLibrary,
            AlbumLibraryService albumLibrary,
            RemoteQueueClient? remoteQueue,
            IUiDispatcher? uiDispatcher,
            INavigationService? navigation,
            TimeProvider timeProvider)
        {
            _api = api;
            _session = session;
            _remoteQueue = remoteQueue;
            _uiDispatcher = uiDispatcher ?? new ImmediateUiDispatcher();
            _navigation = navigation ?? new NavigationService();

            Shell = new ShellViewModel(_session, OnErrorChanged, OnLoadingChanged);
            Playback = new PlaybackCoordinator(
                _api,
                playback,
                _session,
                _remoteQueue,
                _uiDispatcher,
                RunLoadingAsync,
                SetError,
                ClearError,
                message => Shell.SetErrorMessage(message),
                PlaybackSources,
                CreateQueueTrack,
                OnRemotePlaybackSessionReset,
                timeProvider);
            Player = new PlayerViewModel(Playback);
            Queue = new QueueViewModel(Playback);
            Player.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);
            Queue.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);

            ProfileViewModel? profileViewModel = null;
            Library = new LibraryViewModel(
                _api,
                _session,
                libraryStore,
                trackLibrary,
                playlistLibrary,
                albumLibrary,
                _uiDispatcher,
                _navigation,
                RunLoadingAsync,
                SetError,
                ClearError,
                () => ErrorMessage,
                PlayTrackAsync,
                PlayCollectionAsync,
                ownerId => profileViewModel?.ProfileUser != null && profileViewModel.ProfileUser.Id == ownerId
                    ? profileViewModel.ProfileUser.Name
                    : _session.CurrentUser?.Id == ownerId ? AccountName : null,
                PlayFavoritesAsync,
                () => IsLoading);
            Favorites = new FavoritesViewModel(Library);
            Music = new MusicLibraryViewModel(Library);
            Albums = new AlbumsViewModel(Library);
            Search = new SearchViewModel(
                _api,
                _session,
                track => Library.CreateTrackViewModel(
                    track,
                    play: null,
                    queueEntryId: null,
                    selectQueueEntry: null,
                    canSelectQueueEntry: null),
                Library.CreateAlbumViewModel,
                SetError,
                ClearError);
            Profile = profileViewModel = new ProfileViewModel(
                _api,
                _session,
                _navigation,
                track => Library.CreateTrackViewModel(
                    track,
                    play: null,
                    queueEntryId: null,
                    selectQueueEntry: null,
                    canSelectQueueEntry: null),
                Library.CreateAlbumViewModel,
                (playlist, count) => Library.CreatePlaylistViewModel(playlist, count),
                RunLoadingAsync,
                ClearError,
                () => IsLoading,
                UpdateSearchFollowState);
            Search.UserProfileRequested += userId =>
                _ = Profile.LoadUserProfileAsync(userId, cancellationToken: CancellationToken.None);
            Results = new SearchResultsViewModel(Search, () => HasError);
            Results.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);

            SearchCommand = new AsyncRelayCommand(SearchAsync, () => !IsLoading && _api != null);
            LoadMoreCommand = new AsyncRelayCommand(
                LoadMoreAsync,
                () => !IsLoading && _api != null && _hasMoreSearchResults);
            RefreshCommand = new AsyncRelayCommand(
                () => RefreshAsync(cancellationToken: CancellationToken.None),
                () => !IsLoading);
            SignInCommand = new AsyncRelayCommand(
                () => SignInAsync(cancellationToken: CancellationToken.None),
                () => !IsLoading && CanSignIn);
            SignOutCommand = new AsyncRelayCommand(
                () => SignOutAsync(cancellationToken: CancellationToken.None),
                () => !IsLoading && _session.IsConfigured);
            ExploreCommand = new RelayCommand(() => _navigation.Navigate(NativeRoute.Explore, recordHistory: true));
            Home = new HomeViewModel(
                _api,
                track => Library.CreateTrackViewModel(
                    track,
                    play: null,
                    queueEntryId: null,
                    selectQueueEntry: null,
                    canSelectQueueEntry: null),
                Library.OpenCollectionAsync,
                PlayCollectionAsync,
                Playback.PlayTracksAsync,
                Playback.StartRemotePlaybackAsync,
                _remoteQueue != null,
                _session,
                SignInCommand,
                ExploreCommand);

            Library.PlaylistsChanged += OnLibraryPlaylistsChanged;
            OnLibraryPlaylistsChanged();
            _session.Changed += OnSessionChanged;
            ExploreTracks.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasExploreTracks));
        }

        public PlaybackCoordinator Playback { get; }

        public LibraryViewModel Library { get; }

        public HomeViewModel Home { get; }

        public ObservableCollection<TrackViewModel> ExploreTracks { get; } = [];

        public FavoritesViewModel Favorites { get; }

        public MusicLibraryViewModel Music { get; }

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

        public bool HasExploreTracks => ExploreTracks.Count > 0;

        public bool IsSignedIn => _session.CurrentUser != null;

        public string? CurrentAccountId => _session.AccountId;

        public bool IsAuthenticated => IsSignedIn;

        public bool CanLike => IsSignedIn;

        public bool CanSignIn => _session.IsConfigured;

        public string AccountName => _session.CurrentUser?.Name ?? (_session.IsConfigured ? "Not signed in" : "Sign in unavailable");

        public SearchViewModel Search { get; }

        public SearchResultsViewModel Results { get; }

        public ProfileViewModel Profile { get; }

        public ObservableCollection<TrackViewModel> SearchResults => Search.Tracks;

        public AsyncRelayCommand SearchCommand { get; }

        public AsyncRelayCommand LoadMoreCommand { get; }

        public AsyncRelayCommand RefreshCommand { get; }

        public AsyncRelayCommand SignInCommand { get; }

        public AsyncRelayCommand SignOutCommand { get; }

        public RelayCommand ExploreCommand { get; }

        public async Task InitializeAsync(CancellationToken cancellationToken)
        {
            if (_api == null)
                return;

            ClearError();
            var privateDataLoadErrors = new List<Exception>();
            HomeLoadRequest? homeLoadRequest = null;

            await RunLoadingAsync(async token =>
            {
                if (_session.IsConfigured && _session.CurrentUser == null && !Volatile.Read(ref _isSigningIn))
                {
                    // Redeems the saved refresh token once. Marked as a sign-in flow so the resulting user change does not start a second load.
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
                    if (_remoteQueue != null)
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

                await Search.LoadGenresAsync();
                await Search.SearchAsync();
                Replace(ExploreTracks, Search.Tracks);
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
            if (_api == null)
                return;

            ClearError();
            await RunLoadingAsync(async token =>
            {
                await Search.SearchAsync();
                Replace(ExploreTracks, Search.Tracks);
                _hasMoreSearchResults = Search.HasMoreTracks;
                LoadMoreCommand.NotifyCanExecuteChanged();
            }, cancellationToken: CancellationToken.None);
        }

        public async Task LoadMoreAsync()
        {
            if (_api == null)
                return;

            ClearError();
            await Search.LoadMoreTracksAsync();
            Replace(ExploreTracks, Search.Tracks);
            _hasMoreSearchResults = Search.HasMoreTracks;
            LoadMoreCommand.NotifyCanExecuteChanged();
        }

        public async Task RefreshUserDataAsync(CancellationToken cancellationToken)
        {
            if (_api == null || _session.CurrentUser == null)
            {
                Home.ClearForViewerChange();
                using var anonymousLease = _session.Capture(requireSignedIn: false, cancellationToken);
                await Library.RefreshAsync(anonymousLease);
                NotifyAccountProperties();
                return;
            }

            await RunLoadingAsync(async token =>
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
            if (!_session.IsConfigured || _api == null)
                return;

            ClearError();
            await RunLoadingAsync(async token =>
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
            if (!_session.IsConfigured || _api == null)
                return;

            await RunLoadingAsync(async token =>
            {
                await Playback.FlushListenProgressAsync();
                await Playback.ResetListenTrackingAsync();
                await _session.SignOutAsync(token);
                await RefreshUserDataAsync(token);
            }, cancellationToken);

            NotifyAccountProperties();
        }

        public async Task PlayCollectionAsync(CollectionViewModel collection)
        {
            if (Playback.HasRemoteQueue
                && IsSignedIn
                && PlaybackCoordinator.TryGetPlaybackContext(collection, out var context))
            {
                await Playback.StartRemotePlaybackAsync(context, new BeginningPlaybackStart());
                return;
            }

            await Library.OpenCollectionAsync(collection);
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
            Profile.InvalidatePendingRequests();
            Home.InvalidatePendingRequests();
            _session.Changed -= OnSessionChanged;
            Library.PlaylistsChanged -= OnLibraryPlaylistsChanged;
            Favorites.Dispose();
            Music.Dispose();
            Results.Dispose();
            Library.Dispose();
            await Playback.DisposeAsync();
        }

        Task PlayTrackAsync(TrackViewModel track) => Playback.PlayTrackAsync(track);

        IEnumerable<IEnumerable<TrackViewModel>> PlaybackSources()
        {
            yield return Search.Tracks;
            yield return ExploreTracks;
            yield return Home.RecentTracks;
            yield return Library.FavoriteTracks;
            yield return Library.MyTracks;
            if (Library.SelectedCollection != null)
                yield return Library.SelectedCollection.Tracks;
        }

        TrackViewModel CreateQueueTrack(PlaybackQueueEntry entry, PlaybackTrack track) =>
            Library.CreateTrackViewModel(
                new Track(
                    track.Id,
                    track.Title,
                    track.Artist,
                    "Completed",
                    track.DurationSeconds,
                    0,
                    DateTime.UnixEpoch,
                    DateTime.UnixEpoch,
                    track.ArtistUserId ?? string.Empty,
                    [],
                    false),
                PlayTrackAsync,
                entry.Id,
                Playback.SelectRemoteQueueEntryAsync,
                () => Playback.CanControlPlayback);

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

        void OnLibraryPlaylistsChanged() => Home.SetHomePlaylists(Library.Playlists.Take(3));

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
                    HandleSessionChanged(change, signInFlow);
            });
        }

        void HandleSessionChanged(SessionChange change, bool signInFlow)
        {
            Profile.NotifySessionChanged();
            NotifyAccountProperties();
            if (signInFlow || !change.IdentityChanged)
                return;

            if (change.AccountId == null)
                _ = ClearPrivateSessionAsync();
            else if (_loadedAccountId != change.AccountId)
                _ = ResetForAccountChangeAsync();
            else if (_loadedAccountId == null)
                _ = InitializeAsync(cancellationToken: CancellationToken.None);
        }

        async Task ResetForAccountChangeAsync()
        {
            await ClearPrivateSessionAsync();

            if (_session.CurrentUser != null)
                await InitializeAsync(cancellationToken: CancellationToken.None);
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
        }

        Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            Shell.RunAsync(action, cancellationToken);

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
            SearchCommand.NotifyCanExecuteChanged();
            LoadMoreCommand.NotifyCanExecuteChanged();
            RefreshCommand.NotifyCanExecuteChanged();
            SignInCommand.NotifyCanExecuteChanged();
            SignOutCommand.NotifyCanExecuteChanged();
            Library.NotifyApplicationLoadingChanged();
            Profile.NotifyApplicationLoadingChanged();
        }

        [MemberNotNull(nameof(_api))]
        void EnsureSignedIn()
        {
            if (_api == null)
                throw new InvalidOperationException("Musify service configuration is missing.");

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
            OnPropertyChanged(nameof(CurrentAccountId));
            OnPropertyChanged(nameof(IsAuthenticated));
            OnPropertyChanged(nameof(CanLike));
            OnPropertyChanged(nameof(AccountName));
            OnPropertyChanged(nameof(CanSignIn));
            Player.NotifyAccountChanged();
        }

        async Task PlayFavoritesAsync()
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

        void ClearError() => Shell.ClearError();

        void SetError(Exception exception) => Shell.SetError(exception);

        static void Clear<T>(ObservableCollection<T> collection) => collection.Clear();

        static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> items)
        {
            collection.Clear();
            foreach (var item in items)
                collection.Add(item);
        }

        static void Append<T>(ObservableCollection<T> collection, IEnumerable<T> items)
        {
            foreach (var item in items)
                collection.Add(item);
        }

        static void RemoveById(ObservableCollection<TrackViewModel> collection, Guid id)
        {
            var item = collection.FirstOrDefault(track => track.Id == id);
            if (item != null)
                collection.Remove(item);
        }
    }
}
