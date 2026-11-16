using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Mvvm;
using Native.Core.Models;
using Native.Core.Playback;
using Native.Core.Services;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Native.Core.ViewModels;

public sealed class MusifyViewModel : ObservableObject, IDisposable, IAsyncDisposable
{
    private readonly MusifyApiClient? _api;
    private readonly IAuthenticationSession? _authentication;
    private readonly RemoteQueueClient? _remoteQueue;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly INavigationService _navigation;
    private readonly IMediaPlayback _playback;
    private readonly HashSet<Guid> _likedTrackIds = [];
    private readonly List<TrackViewModel> _queue = [];
    private int _loadingCount;
    private string _errorMessage = string.Empty;
    private string _albumActionMessage = string.Empty;
    private bool _isLoading;
    private bool _isPlaying;
    private bool _isShuffle;
    private bool _isRepeat;
    private double _volume = 1;
    private double _positionSeconds;
    private double _seekPositionSeconds;
    private double _durationSeconds;
    private bool _hasMoreSearchResults;
    private bool _albumCreationBlocked;
    private bool _hasListeningStats;
    private bool _isSigningIn;
    private string? _currentUserId;
    private TrackViewModel? _currentTrack;
    private CollectionViewModel? _selectedCollection;
    private TrackViewModel? _selectedTrack;
    private int _queueIndex = -1;
    private string _createPlaylistName = string.Empty;
    private string _createPlaylistDescription = string.Empty;
    private string _createPlaylistVisibility = "Private";
    private string _uploadTitle = string.Empty;
    private string _uploadTags = string.Empty;
    private bool _uploadIsExplicit;
    private NativeRoute _editorReturnRoute = NativeRoute.Library;
    private int _playbackRequestId;
    private readonly ListenTracker? _listenTracker;
    private CancellationTokenSource? _playbackCancellation;
    private int _privateDataGeneration;
    private Task? _disposeTask;
    private CancellationTokenSource? _remotePollingCancellation;
    private Task? _remotePollingTask;
    private DateTimeOffset _lastRemoteCheckpoint = DateTimeOffset.MinValue;
    private long _appliedRemoteVersion = -1;
    private long _lastRemotePositionRevision = -1;
    private Guid? _lastRemoteEntryId;
    private Guid? _preparedPlaybackEntryId;
    private UserProfile? _profileUser;
    private bool _isFollowingProfile;
    private int _profileRequestId;

    public MusifyViewModel(MusifyApiClient api, IMediaPlayback playback, IAuthenticationSession? authentication = null,
        RemoteQueueClient? remoteQueue = null, IUiDispatcher? uiDispatcher = null, INavigationService? navigation = null)
    {
        _api = api;
        _playback = playback;
        _authentication = authentication;
        _remoteQueue = remoteQueue;
        _uiDispatcher = uiDispatcher ?? new ImmediateUiDispatcher();
        _navigation = navigation ?? new NavigationService();
        if (_api is not null)
            _listenTracker = new ListenTracker((listenId, seconds) => _api!.RecordListeningProgressAsync(listenId, seconds), exception => SetError(exception));
        Search = new SearchViewModel(_api, CreateTrackViewModel, CreateAlbumViewModel, SetError, ClearError);
        Search.UserProfileRequested += userId => _ = LoadUserProfileAsync(userId);
        SearchCommand = new AsyncRelayCommand(SearchAsync, () => !IsLoading && _api is not null);
        LoadMoreCommand = new AsyncRelayCommand(LoadMoreAsync, () => !IsLoading && _api is not null && _hasMoreSearchResults);
        RefreshCommand = new AsyncRelayCommand(() => RefreshAsync(), () => !IsLoading);
        SignInCommand = new AsyncRelayCommand(() => SignInAsync(), () => !IsLoading && CanSignIn);
        SignOutCommand = new AsyncRelayCommand(() => SignOutAsync(), () => !IsLoading && _authentication is not null);
        UploadCommand = new RelayCommand(() => { _editorReturnRoute = NativeRoute.Music; _navigation.Navigate(NativeRoute.Upload); });
        CreatePlaylistCommand = new RelayCommand(() =>
        {
            SelectedCollection = null;
            CreatePlaylistName = string.Empty;
            CreatePlaylistDescription = string.Empty;
            CreatePlaylistVisibility = "Private";
            _editorReturnRoute = NativeRoute.Library;
            _navigation.Navigate(NativeRoute.PlaylistEditor);
        });
        ExploreCommand = new RelayCommand(() => _navigation.Navigate(NativeRoute.Explore));
        OpenOwnProfileCommand = new AsyncRelayCommand(async () =>
        {
            if (_authentication?.CurrentUser is { } user) await LoadUserProfileAsync(user.Id);
            else await SignInAsync();
        });
        ListenNowCommand = new AsyncRelayCommand(ListenNowAsync, () => RecentTracks.Count > 0 || Mixes.Any(collection => collection.Mix?.ItemCount > 0));
        PlayFavoritesCommand = new AsyncRelayCommand(PlayFavoritesAsync, () => HasFavoriteTracks);
        PlayPauseCommand = new AsyncRelayCommand(TogglePlaybackAsync, () => CurrentTrack is not null && CanControlPlayback);
        PreviousCommand = new AsyncRelayCommand(PlayPreviousAsync, () => IsSignedIn && CanControlPlayback && _queue.Count > 0);
        NextCommand = new AsyncRelayCommand(PlayNextAsync, () => IsSignedIn && CanControlPlayback && _queue.Count > 0);
        ToggleShuffleCommand = new AsyncRelayCommand(ToggleShuffleAsync, () => IsSignedIn && CanControlPlayback);
        ToggleRepeatCommand = new AsyncRelayCommand(ToggleRepeatAsync, () => IsSignedIn && CanControlPlayback);
        SeekCommand = new AsyncRelayCommand(() => SeekAsync(SeekPositionSeconds), () => CanSeek);
        SavePlaylistCommand = new AsyncRelayCommand(SavePlaylistAsync, () => !IsLoading && !string.IsNullOrWhiteSpace(CreatePlaylistName));
        CancelEditorCommand = new RelayCommand(() => _navigation.Navigate(_editorReturnRoute, recordHistory: false));
        EditPlaylistCommand = new AsyncParameterCommand<CollectionViewModel>(OpenPlaylistEditorAsync, collection => IsSignedIn && collection.Playlist is { } playlist && Playlists.Any(item => item.Playlist?.Id == playlist.Id));
        AddTrackToSelectedPlaylistCommand = new AsyncParameterCommand<TrackViewModel>(track => SelectedCollection?.Playlist is { } playlist ? AddTrackToPlaylistAsync(playlist.Id, track.Id) : Task.CompletedTask, _ => CanManageSelectedCollection);
        RemoveTrackFromSelectedPlaylistCommand = new AsyncParameterCommand<TrackViewModel>(track => SelectedCollection?.Playlist is { } playlist ? RemoveTrackFromPlaylistAsync(playlist.Id, track.Id) : Task.CompletedTask, _ => CanManageSelectedCollection);
        EditTrackCommand = new AsyncParameterCommand<TrackViewModel>(OpenTrackEditorAsync, track => MyTracks.Contains(track));
        DeleteTrackCommand = new AsyncParameterCommand<TrackViewModel>(track => DeleteTrackAsync(track.Id), track => MyTracks.Contains(track));
        CreateAlbumCommand = new RelayCommand(() =>
        {
            SelectedCollection = null;
            CreateAlbumTitle = string.Empty;
            CreateAlbumDescription = string.Empty;
            CreateAlbumReleaseYear = null;
            _albumCreationBlocked = false;
            OnPropertyChanged(nameof(IsAlbumCreationBlocked));
            foreach (var track in MyTracks) track.IsAlbumTrackSelected = false;
            _editorReturnRoute = NativeRoute.Albums;
            _navigation.Navigate(NativeRoute.AlbumEditor);
        });
        ToggleProfileFollowCommand = new AsyncRelayCommand(ToggleProfileFollowAsync, () => ProfileUser is not null && ProfileUser.Id != _currentUserId && IsSignedIn && !IsLoading);
        OpenUserProfileCommand = new AsyncParameterCommand<UserSummary>(user => LoadUserProfileAsync(user.Id));
        TakeOverPlaybackCommand = new AsyncRelayCommand(TakeOverPlaybackAsync, () => IsSignedIn && _remoteQueue is not null && IsPlayingOnAnotherDevice);
        RemoveQueueEntryCommand = new AsyncParameterCommand<TrackViewModel>(RemoveQueueEntryAsync, track => track.QueueEntryId is not null && CanControlPlayback);
        MoveQueueEntryCommand = new AsyncParameterCommand<QueueEntryMoveRequest>(MoveQueueEntryAsync, _ => CanControlPlayback);

        _playback.StateChanged += OnPlaybackStateChanged;
        _playback.Ended += OnPlaybackEnded;
        if (_authentication is not null) _authentication.CurrentUserChanged += OnCurrentUserChanged;
        if (_remoteQueue is not null)
        {
            _remoteQueue.SnapshotChanged += OnRemoteSnapshotChanged;
            _remoteQueue.Error += OnRemoteQueueError;
            _remoteQueue.SessionReset += OnRemoteSessionReset;
        }
        RecentTracks.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasRecentTracks));
        ExploreTracks.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasExploreTracks));
        FavoriteTracks.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasFavoriteTracks));
        Playlists.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasPlaylists));
        Playlists.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(CanManageSelectedCollection));
            EditPlaylistCommand.NotifyCanExecuteChanged();
            AddTrackToSelectedPlaylistCommand.NotifyCanExecuteChanged();
            RemoveTrackFromSelectedPlaylistCommand.NotifyCanExecuteChanged();
        };
        Albums.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasAlbums));
        RecentTracks.CollectionChanged += (_, _) => NotifyHomePresentation();
        Mixes.CollectionChanged += (_, _) => NotifyHomePresentation();
        Playlists.CollectionChanged += (_, _) => NotifyHomePresentation();
        HomePlaylists.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(HasHomePlaylists)); NotifyHomePresentation(); };
        FavoriteTracks.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(FavoriteTrackCount));
            OnPropertyChanged(nameof(FavoriteDurationText));
            OnPropertyChanged(nameof(FavoritesMetadataText));
            PlayFavoritesCommand.NotifyCanExecuteChanged();
        };
    }

    public MusifyViewModel(IMediaPlayback playback, IUiDispatcher? uiDispatcher = null, INavigationService? navigation = null)
        : this(null!, playback, null, null, uiDispatcher, navigation)
    {
        System.Diagnostics.Trace.WriteLine("Musify service configuration is missing. Set MUSIFY_API_BASE_URL before using network features.");
    }

    public event Action? PlaylistSaveRequested;

    public ObservableCollection<TrackViewModel> RecentTracks { get; } = [];
    public ObservableCollection<TrackViewModel> FavoriteTracks { get; } = [];
    public ObservableCollection<TrackViewModel> MyTracks { get; } = [];
    public ObservableCollection<TrackViewModel> ExploreTracks { get; } = [];
    public ObservableCollection<TrackViewModel> Queue { get; } = [];
    public ObservableCollection<CollectionViewModel> Collections { get; } = [];
    public ObservableCollection<CollectionViewModel> Playlists { get; } = [];
    public ObservableCollection<CollectionViewModel> HomePlaylists { get; } = [];
    public ObservableCollection<CollectionViewModel> Albums { get; } = [];
    public ObservableCollection<CollectionViewModel> Mixes { get; } = [];
    public ObservableCollection<AvailableGenre> AvailableGenres { get; } = [];
    public ObservableCollection<string> PlaylistVisibilityOptions { get; } = ["Private", "Public"];
    public int ListeningTracksThisWeek { get; private set; }
    public int ListeningSecondsThisWeek { get; private set; }
    public int ListeningStreakDays { get; private set; }
    public bool HasListeningStats => _hasListeningStats;
    public bool HasHomeContent => RecentTracks.Count > 0 || Mixes.Count > 0 || HomePlaylists.Count > 0;
    public bool HasHomePlaylists => HomePlaylists.Count > 0;
    public bool IsAnonymousHome => !IsSignedIn;
    public string DisplayName => _authentication?.CurrentUser?.Name ?? string.Empty;
    public string Initials => string.Concat(DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(part => char.ToUpperInvariant(part[0])));
    public string HomeNewSongsText => HasHomeContent && HasListeningStats ? ListeningTracksThisWeek.ToString() : "0";
    public string HomeListeningTimeText => HasHomeContent && HasListeningStats ? $"{ListeningSecondsThisWeek / 3600}h {ListeningSecondsThisWeek % 3600 / 60}m" : "0h 0m";
    public string HomeStreakText => $"{(HasHomeContent && HasListeningStats ? ListeningStreakDays : 0)} days";
    public int FavoriteTrackCount => FavoriteTracks.Count;
    public string FavoriteDurationText
    {
        get
        {
            var seconds = (int)FavoriteTracks.Sum(track => Math.Max(0, track.Track.Duration));
            return $"{seconds / 60} min {seconds % 60:00} s";
        }
    }
    public string FavoritesMetadataText => $"{FavoriteTrackCount} songs· {FavoriteDurationText} · Public";
    public string ListeningTimeThisWeekText => TimeSpan.FromSeconds(Math.Max(0, ListeningSecondsThisWeek)).ToString(@"h\:mm");

    public string SearchText { get => Search.Query; set { Search.Query = value; OnPropertyChanged(); } }
    public string CreatePlaylistName { get => _createPlaylistName; set { if (SetProperty(ref _createPlaylistName, value)) SavePlaylistCommand.NotifyCanExecuteChanged(); } }
    public string CreatePlaylistDescription { get => _createPlaylistDescription; set => SetProperty(ref _createPlaylistDescription, value); }
    public string CreatePlaylistVisibility { get => _createPlaylistVisibility; set { if (SetProperty(ref _createPlaylistVisibility, value)) OnPropertyChanged(nameof(CreatePlaylistIsPublic)); } }
    public bool CreatePlaylistIsPublic { get => CreatePlaylistVisibility == "Public"; set => CreatePlaylistVisibility = value ? "Public" : "Private"; }
    public string CreateAlbumTitle { get; set; } = string.Empty;
    public string CreateAlbumDescription { get; set; } = string.Empty;
    public int? CreateAlbumReleaseYear { get; set; }
    public string UploadTitle { get => _uploadTitle; set => SetProperty(ref _uploadTitle, value); }
    public string UploadTags { get => _uploadTags; set => SetProperty(ref _uploadTags, value); }
    public bool UploadIsExplicit { get => _uploadIsExplicit; set => SetProperty(ref _uploadIsExplicit, value); }
    public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
    public string AlbumActionMessage { get => _albumActionMessage; private set => SetProperty(ref _albumActionMessage, value); }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                SearchCommand.NotifyCanExecuteChanged();
                LoadMoreCommand.NotifyCanExecuteChanged();
                RefreshCommand.NotifyCanExecuteChanged();
                SignInCommand.NotifyCanExecuteChanged();
                SignOutCommand.NotifyCanExecuteChanged();
                SavePlaylistCommand.NotifyCanExecuteChanged();
                ToggleProfileFollowCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(IsBusy));
            }
        }
    }
    public bool HasRecentTracks => RecentTracks.Count > 0;
    public bool HasExploreTracks => ExploreTracks.Count > 0;
    public bool HasFavoriteTracks => FavoriteTracks.Count > 0;
    public bool HasPlaylists => Playlists.Count > 0;
    public bool HasAlbums => Albums.Count > 0;
    public bool IsAlbumCreationBlocked => _albumCreationBlocked;
    public bool IsBusy => IsLoading;
    public bool IsSignedIn => _authentication?.CurrentUser is not null;
    public string? CurrentAccountId => _authentication?.CurrentUser?.Id;
    public bool IsAuthenticated => IsSignedIn;
    public bool CanLike => IsSignedIn;
    public bool IsPlaybackOwnedByThisDevice => _remoteQueue is null || _remoteQueue.OwnsPlayback;
    public bool IsPlayingOnAnotherDevice
    {
        get
        {
            var remoteQueue = _remoteQueue;
            return IsSignedIn && remoteQueue is not null && remoteQueue.Snapshot?.State.ActiveDeviceId is { } activeDeviceId && activeDeviceId != remoteQueue.DeviceId;
        }
    }
    private bool CanControlPlayback => _remoteQueue is null || _remoteQueue.OwnsPlayback || !IsSignedIn;
    public bool CanSeek => HasCurrentTrack && CanControlPlayback;
    public bool CanSignIn => _authentication?.IsConfigured == true;
    public string AccountName => _authentication?.CurrentUser?.Name ?? (_authentication is null ? "Sign in unavailable" : "Not signed in");
    public string PlaybackActionText => IsPlaying ? "Pause" : "Play";
    public SearchViewModel Search { get; }
    public UserProfile? ProfileUser
    {
        get => _profileUser;
        private set { if (SetProperty(ref _profileUser, value)) ToggleProfileFollowCommand.NotifyCanExecuteChanged(); }
    }
    public bool IsOwnProfile => IsSignedIn && ProfileUser?.Id == _authentication?.CurrentUser?.Id;
    public bool IsFollowingProfile
    {
        get => _isFollowingProfile;
        private set { if (SetProperty(ref _isFollowingProfile, value)) ToggleProfileFollowCommand.NotifyCanExecuteChanged(); }
    }
    public ObservableCollection<TrackViewModel> ProfileTracks { get; } = [];
    public ObservableCollection<CollectionViewModel> ProfileAlbums { get; } = [];
    public ObservableCollection<CollectionViewModel> ProfilePlaylists { get; } = [];
    public ObservableCollection<TrackViewModel> SearchResults => Search.Tracks;
    public bool IsPlaying
    {
        get => _isPlaying;
        private set
        {
            if (SetProperty(ref _isPlaying, value)) OnPropertyChanged(nameof(PlaybackActionText));
        }
    }
    public bool IsShuffle { get => _isShuffle; private set => SetProperty(ref _isShuffle, value); }
    public bool IsRepeat { get => _isRepeat; private set => SetProperty(ref _isRepeat, value); }
    public double Volume { get => _volume; set { if (SetProperty(ref _volume, Math.Clamp(value, 0, 1))) _playback.SetVolume(_volume); } }
    public double PositionSeconds { get => _positionSeconds; private set => SetProperty(ref _positionSeconds, value); }
    public double SeekPositionSeconds { get => _seekPositionSeconds; set => SetProperty(ref _seekPositionSeconds, value); }
    public double DurationSeconds { get => _durationSeconds; private set => SetProperty(ref _durationSeconds, value); }
    public string PositionText => FormatTime(PositionSeconds);
    public string DurationText => FormatTime(DurationSeconds);
    public TrackViewModel? CurrentTrack
    {
        get => _currentTrack;
        private set
        {
            if (SetProperty(ref _currentTrack, value))
            {
                PlayPauseCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(HasCurrentTrack));
                OnPropertyChanged(nameof(CanSeek));
                SeekCommand.NotifyCanExecuteChanged();
            }
        }
    }
    public bool HasCurrentTrack => CurrentTrack is not null;
    public TrackViewModel? SelectedTrack { get => _selectedTrack; private set => SetProperty(ref _selectedTrack, value); }
    public CollectionViewModel? SelectedCollection { get => _selectedCollection; private set { if (SetProperty(ref _selectedCollection, value)) OnPropertyChanged(nameof(CanManageSelectedCollection)); } }
    public bool CanManageSelectedCollection => IsSignedIn && SelectedCollection?.Playlist is { } playlist && Playlists.Any(item => item.Playlist?.Id == playlist.Id);
    public IReadOnlyList<TrackViewModel> CurrentQueue => _queue;

    public AsyncRelayCommand SearchCommand { get; }
    public AsyncRelayCommand LoadMoreCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand OpenOwnProfileCommand { get; }
    public AsyncRelayCommand SignInCommand { get; }
    public AsyncRelayCommand SignOutCommand { get; }
    public RelayCommand UploadCommand { get; }
    public RelayCommand CreatePlaylistCommand { get; }
    public RelayCommand CreateAlbumCommand { get; }
    public RelayCommand ExploreCommand { get; }
    public AsyncRelayCommand ListenNowCommand { get; }
    public AsyncRelayCommand PlayFavoritesCommand { get; }
    public AsyncRelayCommand PlayPauseCommand { get; }
    public AsyncRelayCommand PreviousCommand { get; }
    public AsyncRelayCommand NextCommand { get; }
    public AsyncRelayCommand ToggleShuffleCommand { get; }
    public AsyncRelayCommand ToggleRepeatCommand { get; }
    public AsyncRelayCommand SeekCommand { get; }
    public AsyncRelayCommand SavePlaylistCommand { get; }
    public RelayCommand CancelEditorCommand { get; }
    public AsyncParameterCommand<CollectionViewModel> EditPlaylistCommand { get; }
    public AsyncParameterCommand<TrackViewModel> AddTrackToSelectedPlaylistCommand { get; }
    public AsyncParameterCommand<TrackViewModel> RemoveTrackFromSelectedPlaylistCommand { get; }
    public AsyncParameterCommand<TrackViewModel> EditTrackCommand { get; }
    public AsyncParameterCommand<TrackViewModel> DeleteTrackCommand { get; }
    public AsyncRelayCommand ToggleProfileFollowCommand { get; }
    public AsyncParameterCommand<UserSummary> OpenUserProfileCommand { get; }
    public AsyncRelayCommand TakeOverPlaybackCommand { get; }
    public AsyncParameterCommand<TrackViewModel> RemoveQueueEntryCommand { get; }
    public AsyncParameterCommand<QueueEntryMoveRequest> MoveQueueEntryCommand { get; }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_api is null) return;
        ClearError();
        var privateDataLoadErrors = new List<Exception>();
        await RunLoadingAsync(async token =>
        {
            if (_authentication is { CurrentUser: null } && !Volatile.Read(ref _isSigningIn))
            {
                // Redeems the saved refresh token once. Marked as a sign-in flow so the resulting user change does not start a second load.
                Volatile.Write(ref _isSigningIn, true);
                try { await _authentication.RestoreSessionAsync(token); }
                finally { Volatile.Write(ref _isSigningIn, false); }
            }

            var userIdForLoad = _authentication?.CurrentUser?.Id;
            if (_authentication?.CurrentUser is { } currentUser)
            {
                _currentUserId = currentUser.Id;
                if (_remoteQueue is not null)
                {
                    try
                    {
                        var snapshot = await _remoteQueue.RestoreAsync(token);
                        ApplyRemoteSnapshot(snapshot);
                        StartRemotePolling(token);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                    catch (Exception exception) { SetError(exception); }
                }
                try
                {
                    var libraryError = await LoadUserDataAsync(currentUser.Id, token);
                    if (libraryError is not null) privateDataLoadErrors.Add(libraryError);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                if (userIdForLoad != _currentUserId) return;
                var mixesResult = await TryLoadAsync(() => _api!.GetMixesAsync(token), token);
                if (userIdForLoad != _currentUserId) return;
                if (mixesResult.Error is null)
                    Replace(Mixes, mixesResult.Value!.Take(6).Select(mix => new CollectionViewModel(mix.Title, mix.Subtitle, mix.ItemCount, OpenCollectionAsync, PlayCollectionAsync, mix: mix)));
                else privateDataLoadErrors.Add(mixesResult.Error);
            }
            else
            {
                _currentUserId = null;
                SetListeningStatsAvailable(false);
                Clear(FavoriteTracks);
                Clear(MyTracks);
                Clear(Playlists);
                Clear(HomePlaylists);
                Clear(Albums);
                Clear(Collections);
                Clear(Mixes);
            }

            await Search.LoadGenresAsync();
            await Search.SearchAsync();
            Replace(ExploreTracks, Search.Tracks);
            _hasMoreSearchResults = Search.HasMoreTracks;
            LoadMoreCommand.NotifyCanExecuteChanged();
            if (_currentUserId is not null)
            {
                SetListeningStatsAvailable(false);
                var historyResult = await TryLoadAsync(() => _api!.GetListeningHistoryAsync(_currentUserId, token), token);
                if (userIdForLoad != _currentUserId) return;
                if (historyResult.Error is null)
                {
                    Replace(RecentTracks, historyResult.Value!.Take(10).Select(CreateTrackViewModel));
                    OnPropertyChanged(nameof(HasRecentTracks));
                }
                else privateDataLoadErrors.Add(historyResult.Error);

                var statsResult = await TryLoadAsync(() => _api!.GetListeningStatsAsync(_currentUserId, token), token);
                if (userIdForLoad != _currentUserId) return;
                if (statsResult.Error is null)
                {
                    ListeningTracksThisWeek = statsResult.Value!.TracksThisWeek;
                    ListeningSecondsThisWeek = statsResult.Value.SecondsThisWeek;
                    ListeningStreakDays = statsResult.Value.StreakDays;
                    SetListeningStatsAvailable(true);
                    OnPropertyChanged(nameof(ListeningTracksThisWeek));
                    OnPropertyChanged(nameof(ListeningSecondsThisWeek));
                    OnPropertyChanged(nameof(ListeningStreakDays));
                    OnPropertyChanged(nameof(ListeningTimeThisWeekText));
                }
                else privateDataLoadErrors.Add(statsResult.Error);
            }
            if (privateDataLoadErrors.Count > 0)
                SetError(new AggregateException("Some signed-in data could not be loaded.", privateDataLoadErrors));
        }, cancellationToken);
        NotifyAccountProperties();
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default) => InitializeAsync(cancellationToken);

    public async Task SearchAsync()
    {
        if (_api is null) return;
        ClearError();
        await RunLoadingAsync(async token =>
        {
            await Search.SearchAsync();
            Replace(ExploreTracks, Search.Tracks);
            _hasMoreSearchResults = Search.HasMoreTracks;
            LoadMoreCommand.NotifyCanExecuteChanged();
        });
    }

    public async Task LoadMoreAsync()
    {
        if (_api is null) return;
        ClearError();
        await Search.LoadMoreTracksAsync();
        Replace(ExploreTracks, Search.Tracks);
        _hasMoreSearchResults = Search.HasMoreTracks;
        LoadMoreCommand.NotifyCanExecuteChanged();
    }

    public async Task RefreshUserDataAsync(CancellationToken cancellationToken = default)
    {
        if (_api is null || _authentication?.CurrentUser is not { } user)
        {
            _currentUserId = null;
            SetListeningStatsAvailable(false);
            Clear(FavoriteTracks);
            Clear(MyTracks);
            Clear(Playlists);
            Clear(Albums);
            Clear(Collections);
            _likedTrackIds.Clear();
            Clear(Mixes);
            Replace(RecentTracks, []);
            ListeningTracksThisWeek = 0;
            ListeningSecondsThisWeek = 0;
            ListeningStreakDays = 0;
            OnPropertyChanged(nameof(ListeningTracksThisWeek));
            OnPropertyChanged(nameof(ListeningSecondsThisWeek));
            OnPropertyChanged(nameof(ListeningStreakDays));
            OnPropertyChanged(nameof(ListeningTimeThisWeekText));
            NotifyAccountProperties();
            return;
        }

        _currentUserId = user.Id;
        await RunLoadingAsync(async token =>
        {
            var error = await LoadUserDataAsync(user.Id, token);
            if (error is not null) throw error;
        }, cancellationToken);
        NotifyAccountProperties();
    }

    public async Task SignInAsync(CancellationToken cancellationToken = default)
    {
        if (_authentication is null || _api is null) return;
        ClearError();
        await RunLoadingAsync(async token =>
        {
            Volatile.Write(ref _isSigningIn, true);
            try
            {
                await _authentication.SignInAsync(token);
                if (_authentication.CurrentUser is { } user)
                {
                    if (_currentUserId is not null && _currentUserId != user.Id) await ClearPrivateSessionAsync();
                    await InitializeAsync(token);
                }
            }
            finally { Volatile.Write(ref _isSigningIn, false); }
        }, cancellationToken);
        NotifyAccountProperties();
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        if (_authentication is null || _api is null) return;
        await RunLoadingAsync(async token =>
        {
            await FlushListenProgressAsync();
            if (_listenTracker is not null) await _listenTracker.ResetAsync();
            await _authentication.SignOutAsync(token);
            await RefreshUserDataAsync(token);
        }, cancellationToken);
        NotifyAccountProperties();
    }

    public async Task LoadAvailableGenresAsync()
    {
        if (_api is null || AvailableGenres.Count > 0) return;
        await RunLoadingAsync(async token => Replace(AvailableGenres, await _api.GetAvailableGenresAsync(token)));
    }

    public async Task UploadTrackAsync(TrackUploadRequest request, CancellationToken cancellationToken = default, bool navigateToMusic = true)
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        var userId = _currentUserId;
        ClearError();
        using var uploadCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        void CancelUpload(object? sender, EventArgs eventArgs)
        {
            try { uploadCancellation.Cancel(); }
            catch (ObjectDisposedException) { }
        }
        if (_authentication is not null) _authentication.CurrentUserChanged += CancelUpload;
        try
        {
            await RunLoadingAsync(async token =>
            {
                EnsureSignedIn();
                await _api!.UploadTrackAsync(request, token);
                if (generation != Volatile.Read(ref _privateDataGeneration) || userId != _currentUserId) return;
                if (userId is not null)
                {
                    var page = await _api!.GetUserTracksAsync(userId, 1, 50, token);
                    if (generation != Volatile.Read(ref _privateDataGeneration) || userId != _currentUserId) return;
                    Replace(MyTracks, page.Items.Where(track => track.OwnerUserId == _currentUserId).Select(CreateTrackViewModel));
                }
                if (navigateToMusic) _navigation.Navigate(NativeRoute.Music);
            }, uploadCancellation.Token);
        }
        finally
        {
            if (_authentication is not null) _authentication.CurrentUserChanged -= CancelUpload;
        }
    }

    public async Task CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            await _api!.CreatePlaylistAsync(request, token);
            if (_currentUserId is not null) await LoadCollectionsAsync(_currentUserId, token);
            SelectedCollection = null;
            CreatePlaylistName = string.Empty;
            CreatePlaylistDescription = string.Empty;
            _navigation.Navigate(NativeRoute.Library);
        }, cancellationToken);
    }

    public async Task CreatePlaylistWithCoverAsync(string name, string? description, string visibility, PictureUploadRequest picture, Stream content, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            var reservation = await _api!.ReservePlaylistPictureAsync(picture, token);
            await _api!.UploadPictureAsync(reservation, content, token);
            await _api!.CreatePlaylistAsync(new PlaylistWriteRequest(name.Trim(), description, visibility, reservation.IntentId), token);
            if (_currentUserId is not null) await LoadCollectionsAsync(_currentUserId, token);
            SelectedCollection = null;
            CreatePlaylistName = string.Empty;
            CreatePlaylistDescription = string.Empty;
            _navigation.Navigate(NativeRoute.Library);
        }, cancellationToken);
    }

    public async Task CreateAlbumWithCoverAsync(string title, string? description, int? releaseYear, PictureUploadRequest picture, Stream content, IReadOnlyCollection<Guid>? selectedTrackIds = null, CancellationToken cancellationToken = default)
    {
        if (_albumCreationBlocked)
        {
            SetError(new InvalidOperationException("This album was already created. Open a new album form before creating another one."));
            return;
        }

        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            var ownerTracks = MyTracks.Where(track => track.Track.OwnerUserId == _currentUserId).ToDictionary(track => track.Id);
            var trackIds = (selectedTrackIds ?? MyTracks.Where(track => track.IsAlbumTrackSelected).Select(track => track.Id).ToArray()).Distinct().ToArray();
            if (trackIds.Any(trackId => !ownerTracks.ContainsKey(trackId)))
                throw new InvalidOperationException("Only your own tracks can be added to this album.");

            var reservation = await _api!.ReserveAlbumPictureAsync(picture, token);
            await _api!.UploadPictureAsync(reservation, content, token);
            Album album;
            _albumCreationBlocked = true;
            OnPropertyChanged(nameof(IsAlbumCreationBlocked));
            try
            {
                album = await _api!.CreateAlbumAsync(new AlbumWriteRequest(title.Trim(), description, releaseYear, reservation.IntentId), token);
            }
            catch (MusifyApiException exception) when (exception.StatusCode is { } statusCode && (int)statusCode is >= 400 and < 500)
            {
                _albumCreationBlocked = false;
                OnPropertyChanged(nameof(IsAlbumCreationBlocked));
                throw;
            }
            catch (Exception exception)
            {
                SetError(new InvalidOperationException($"Album creation could not be confirmed. Check your library before starting a new album form. {exception.Message}", exception));
                return;
            }
            try
            {
                foreach (var trackId in trackIds)
                    await _api!.AddTrackToAlbumAsync(album.Id, trackId, token);
            }
            catch (Exception addTrackException)
            {
                var recoveryMessage = $"The album was created, but not all selected tracks could be added. The album has been opened so you can review it. {addTrackException.Message}";
                try
                {
                    var recoveryLibraryError = _currentUserId is null ? null : await LoadUserDataAsync(_currentUserId, token);
                    if (recoveryLibraryError is not null) throw recoveryLibraryError;
                    var createdAlbum = Albums.FirstOrDefault(item => item.Album?.Id == album.Id);
                    if (createdAlbum is null)
                    {
                        _navigation.Navigate(NativeRoute.Albums);
                    }
                    else
                    {
                        await OpenCollectionAsync(createdAlbum);
                    }
                }
                catch (Exception recoveryException)
                {
                    _navigation.Navigate(NativeRoute.Albums);
                    recoveryMessage = $"The album was created, but not all selected tracks could be added. Library refresh failed: {recoveryException.Message}";
                }
                foreach (var track in MyTracks) track.IsAlbumTrackSelected = false;
                SetError(new InvalidOperationException(recoveryMessage, addTrackException));
                return;
            }
            foreach (var track in MyTracks) track.IsAlbumTrackSelected = false;
            var refreshLibraryError = _currentUserId is null ? null : await LoadUserDataAsync(_currentUserId, token);
            if (refreshLibraryError is not null) SetError(refreshLibraryError);
            CreateAlbumTitle = string.Empty;
            CreateAlbumDescription = string.Empty;
            CreateAlbumReleaseYear = null;
            _navigation.Navigate(NativeRoute.Albums);
        }, cancellationToken);
    }

    public async Task UpdatePlaylistAsync(Guid playlistId, PlaylistUpdateRequest request, CancellationToken cancellationToken = default)
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            var updatedPlaylist = await _api!.UpdatePlaylistAsync(playlistId, request, token);
            if (generation != Volatile.Read(ref _privateDataGeneration) || _authentication?.CurrentUser is null) return;
            if (_currentUserId is not null) await LoadCollectionsAsync(_currentUserId, token);
            if (generation != Volatile.Read(ref _privateDataGeneration) || _authentication?.CurrentUser is null) return;
            var refreshed = Playlists.FirstOrDefault(item => item.Playlist?.Id == playlistId);
            if (refreshed is null)
            {
                refreshed = new CollectionViewModel(updatedPlaylist.Name, updatedPlaylist.Description, null,
                    OpenCollectionAsync, PlayCollectionAsync, playlist: updatedPlaylist,
                    coverUrl: _api.GetPlaylistCoverUri(updatedPlaylist.Id).ToString());
                Playlists.Add(refreshed);
                Replace(Collections, Playlists.Concat(Albums));
            }
            await OpenCollectionAsync(refreshed);
        }, cancellationToken);
    }

    public async Task UpdatePlaylistWithCoverAsync(Guid playlistId, PlaylistUpdateRequest request, PictureUploadRequest picture,
        Stream content, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            var reservation = await _api!.ReservePlaylistPictureAsync(picture, token);
            await _api.UploadPictureAsync(reservation, content, token);
            await UpdatePlaylistAsync(playlistId, request with { NewPictureIntentId = reservation.IntentId }, token);
        }, cancellationToken);
    }

    public Task SubmitUploadAsync(TrackUploadRequest request, CancellationToken cancellationToken = default) => UploadTrackAsync(request, cancellationToken);

    private Task SavePlaylistAsync() { PlaylistSaveRequested?.Invoke(); return Task.CompletedTask; }

    private async Task OpenPlaylistEditorAsync(CollectionViewModel collection)
    {
        SelectedCollection = collection;
        CreatePlaylistName = collection.Playlist!.Name;
        CreatePlaylistDescription = collection.Playlist.Description ?? string.Empty;
        CreatePlaylistVisibility = collection.Playlist.Visibility;
        _editorReturnRoute = NativeRoute.Collection;
        _navigation.Navigate(NativeRoute.PlaylistEditor);
        await Task.CompletedTask;
    }

    private Task OpenTrackEditorAsync(TrackViewModel track)
    {
        SelectedTrack = track;
        _editorReturnRoute = NativeRoute.Music;
        _navigation.Navigate(NativeRoute.TrackEditor);
        return Task.CompletedTask;
    }

    private async Task<IReadOnlyList<Track>> LoadMixTracksAsync(Guid mixId, CancellationToken cancellationToken)
    {
        var mix = await _api!.GetMixAsync(mixId, cancellationToken);
        return await Task.WhenAll(mix.Items.Select(item => _api!.GetTrackAsync(item.TrackId, cancellationToken)));
    }

    public async Task UpdateTrackAsync(Guid trackId, TrackUpdateRequest request, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            await _api!.UpdateTrackAsync(trackId, request, token);
            await RefreshUserDataAsync(token);
        }, cancellationToken);
    }

    public async Task UpdateTrackWithCoverAsync(Guid trackId, string title, IReadOnlyList<string> tags,
        PictureUploadRequest picture, Stream content, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            var reservation = await _api!.ReserveTrackPictureAsync(picture, token);
            await _api.UploadPictureAsync(reservation, content, token);
            await _api.UpdateTrackAsync(trackId, new TrackUpdateRequest(title.Trim(), tags, reservation.IntentId), token);
            await RefreshUserDataAsync(token);
        }, cancellationToken);
    }

    public async Task DeleteTrackAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            await _api!.DeleteTrackAsync(trackId, token);
            await RefreshUserDataAsync(token);
        }, cancellationToken);
    }

    public async Task DeletePlaylistAsync(Guid playlistId, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            await _api!.DeletePlaylistAsync(playlistId, token);
            SelectedCollection = null;
            await RefreshUserDataAsync(token);
            _navigation.Navigate(NativeRoute.Library);
        }, cancellationToken);
    }

    public async Task LoadUserProfileAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (_api is null || string.IsNullOrWhiteSpace(userId)) return;
        var requestId = Interlocked.Increment(ref _profileRequestId);
        var viewerGeneration = Volatile.Read(ref _privateDataGeneration);
        ClearError();
        await RunLoadingAsync(async token =>
        {
            var profileTask = _api.GetUserProfileAsync(userId, token);
            var tracksTask = FetchAllPagesAsync(page => _api.GetUserTracksAsync(userId, page, 50, token));
            var albumsTask = FetchAllPagesAsync(page => _api.GetUserAlbumsAsync(userId, page, 50, token));
            var playlistsTask = FetchAllPagesAsync(page => _api.GetUserPlaylistsAsync(userId, onlyPublic: userId != _currentUserId, pageNumber: page, pageSize: 50, cancellationToken: token));
            await Task.WhenAll(profileTask, tracksTask, albumsTask, playlistsTask);
            var profilePlaylists = await LoadPlaylistSummariesAsync(await playlistsTask, token);
            if (requestId != Volatile.Read(ref _profileRequestId) || viewerGeneration != Volatile.Read(ref _privateDataGeneration)) return;

            var profile = await profileTask;
            ProfileUser = profile;
            IsFollowingProfile = profile.IsFollowing;
            Replace(ProfileTracks, (await tracksTask)
                .Where(track => track.OwnerUserId == userId && string.Equals(track.AudioStatus, "Completed", StringComparison.OrdinalIgnoreCase))
                .Select(CreateTrackViewModel));
            Replace(ProfileAlbums, (await albumsTask).Select(CreateAlbumViewModel));
            Replace(ProfilePlaylists, profilePlaylists);
            _navigation.Navigate(NativeRoute.UserProfile);
        }, cancellationToken);
    }

    private async Task ToggleProfileFollowAsync()
    {
        if (_api is null || ProfileUser is not { } profile || profile.Id == _currentUserId) return;
        var generation = Volatile.Read(ref _privateDataGeneration);
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            if (IsFollowingProfile) await _api.UnfollowUserAsync(profile.Id, token);
            else await _api.FollowUserAsync(profile.Id, token);
            if (generation != Volatile.Read(ref _privateDataGeneration) || _authentication?.CurrentUser is null || ProfileUser?.Id != profile.Id) return;
            IsFollowingProfile = !IsFollowingProfile;
            ProfileUser = profile with
            {
                IsFollowing = IsFollowingProfile,
                FollowersCount = Math.Max(0, profile.FollowersCount + (IsFollowingProfile ? 1 : -1))
            };
            for (var index = 0; index < Search.Users.Count; index++)
                if (Search.Users[index].Id == profile.Id)
                    Search.Users[index] = Search.Users[index] with { IsFollowedByViewer = IsFollowingProfile };
        });
    }

    public async Task AddTrackToPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            await _api!.AddTrackToPlaylistAsync(playlistId, trackId, token);
            await OpenCollectionAsync(Playlists.FirstOrDefault(item => item.Playlist?.Id == playlistId));
        }, cancellationToken);
    }

    public async Task RemoveTrackFromPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken = default)
    {
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            await _api!.RemoveTrackFromPlaylistAsync(playlistId, trackId, token);
            await OpenCollectionAsync(Playlists.FirstOrDefault(item => item.Playlist?.Id == playlistId));
        }, cancellationToken);
    }

    public async Task AddAlbumToPlaylistAsync(Guid albumId, Guid playlistId, CancellationToken cancellationToken = default)
    {
        AlbumActionMessage = string.Empty;
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            var album = Albums.FirstOrDefault(item => item.Album?.Id == albumId)?.Album
                ?? throw new InvalidOperationException("The album is no longer in your library.");
            var playlist = Playlists.FirstOrDefault(item => item.Playlist?.Id == playlistId)?.Playlist
                ?? throw new InvalidOperationException("The playlist is no longer in your library.");
            var addedCount = await _api!.AddAlbumToPlaylistAsync(playlistId, albumId, token);
            AlbumActionMessage = addedCount == 0
                ? $"«{album.Title}» ya estaba en «{playlist.Name}»."
                : $"Se añadió «{album.Title}» a «{playlist.Name}».";
        }, cancellationToken);
    }

    public async Task OpenCollectionAsync(CollectionViewModel? collection)
    {
        if (collection is null) return;
        ClearError();
        SelectedCollection = collection;
        _navigation.Navigate(NativeRoute.Collection);
        await RunLoadingAsync(async token =>
        {
            IReadOnlyList<Track>? tracks = collection.Playlist is { } playlist
                ? await FetchAllPagesAsync(pageNumber => _api!.GetPlaylistTracksAsync(playlist.Id, pageNumber, 50, token))
                : collection.Album is { } album
                    ? await FetchAllPagesAsync(pageNumber => _api!.GetAlbumTracksAsync(album.Id, pageNumber, 50, token))
                    : collection.Mix is { } mix
                        ? await LoadMixTracksAsync(mix.Id, token)
                    : null;
            if (tracks is not null)
            {
                Replace(collection.Tracks, tracks.Select(CreateTrackViewModel));
            }
        });
    }

    public async Task PlayCollectionAsync(CollectionViewModel collection)
    {
        if (_remoteQueue is not null && IsSignedIn && TryGetPlaybackContext(collection, out var context))
        {
            await StartRemotePlaybackAsync(context, new BeginningPlaybackStart());
            return;
        }
        await OpenCollectionAsync(collection);
        await PlayTracksAsync(collection.Tracks.ToList());
    }

    public void Seek(double positionSeconds)
    {
        _ = SeekAsync(positionSeconds);
    }

    public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken = default)
    {
        if (!CanSeek) return Task.CompletedTask;
        var position = Math.Clamp(positionSeconds, 0, DurationSeconds);
        if (_remoteQueue is not null && IsSignedIn)
        {
            return RunLoadingAsync(async token =>
            {
                if (!_remoteQueue.OwnsPlayback || _remoteQueue.Snapshot?.State.CurrentEntryId is not { } entryId) return;
                _listenTracker?.Interrupt();
                await ExecuteRemoteOperationAsync(new SeekPlaybackOperation(entryId, position), token);
            }, cancellationToken);
        }
        _listenTracker?.Interrupt();
        _playback.Seek(position);
        return Task.CompletedTask;
    }
    public void SetVolume(double volume) => Volume = volume;

    public void Dispose()
    {
        _ = DisposeAsync();
    }

    public ValueTask DisposeAsync()
    {
        Task disposeTask;
        lock (_queue)
            disposeTask = _disposeTask ??= DisposeCoreAsync();
        return new ValueTask(disposeTask);
    }

    private async Task<Exception?> LoadUserDataAsync(string userId, CancellationToken cancellationToken)
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        var likedTask = TryLoadAsync(() => FetchAllPagesAsync(page => _api!.GetLikedTracksAsync(page, 50, cancellationToken)), cancellationToken);
        var tracksTask = TryLoadAsync(() => FetchAllPagesAsync(page => _api!.GetUserTracksAsync(userId, page, 50, cancellationToken)), cancellationToken);
        var playlistsTask = TryLoadAsync(() => FetchAllPagesAsync(page => _api!.GetUserPlaylistsAsync(userId, pageNumber: page, pageSize: 50, cancellationToken: cancellationToken)), cancellationToken);
        var albumsTask = TryLoadAsync(() => FetchAllPagesAsync(page => _api!.GetUserAlbumsAsync(userId, page, 50, cancellationToken)), cancellationToken);
        await Task.WhenAll(likedTask, tracksTask, playlistsTask, albumsTask);
        if (generation != Volatile.Read(ref _privateDataGeneration) || userId != _currentUserId) return null;

        var errors = new List<Exception>();
        var liked = await likedTask;
        if (liked.Error is null)
        {
            _likedTrackIds.Clear();
            foreach (var track in liked.Value!) _likedTrackIds.Add(track.Id);
            Replace(FavoriteTracks, liked.Value.Select(CreateTrackViewModel));
        }
        else errors.Add(liked.Error);

        var tracks = await tracksTask;
        if (tracks.Error is null)
        {
            Replace(MyTracks, tracks.Value!.Where(track => track.OwnerUserId == userId).Select(CreateTrackViewModel));
        }
        else errors.Add(tracks.Error);

        var playlistPage = await playlistsTask;
        if (playlistPage.Error is null)
        {
            var playlistErrors = new List<Exception>();
            var playlistSummaries = await LoadPlaylistSummariesAsync(playlistPage.Value!, cancellationToken, playlistErrors);
            if (generation != Volatile.Read(ref _privateDataGeneration) || userId != _currentUserId) return null;
            errors.AddRange(playlistErrors);
            Replace(Playlists, playlistSummaries);
            Replace(HomePlaylists, Playlists.Take(3));
        }
        else errors.Add(playlistPage.Error);

        var albums = await albumsTask;
        if (albums.Error is null)
        {
            Replace(Albums, albums.Value!.Select(CreateAlbumViewModel));
        }
        else errors.Add(albums.Error);

        Replace(Collections, Playlists.Concat(Albums));
        return errors.Count == 0 ? null : new AggregateException("Some of the signed-in library data could not be loaded.", errors);
    }

    private async Task LoadCollectionsAsync(string userId, CancellationToken cancellationToken)
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        var playlists = await FetchAllPagesAsync(page => _api!.GetUserPlaylistsAsync(userId, pageNumber: page, pageSize: 50, cancellationToken: cancellationToken));
        var playlistErrors = new List<Exception>();
        var playlistCollections = await LoadPlaylistSummariesAsync(playlists, cancellationToken, playlistErrors);
        if (generation != Volatile.Read(ref _privateDataGeneration) || userId != _currentUserId) return;
        Replace(Playlists, playlistCollections);
        Replace(HomePlaylists, Playlists.Take(3));
        Replace(Collections, Playlists.Concat(Albums));
        if (playlistErrors.Count > 0) SetError(new AggregateException("Some playlist details could not be loaded.", playlistErrors));
    }

    private TrackViewModel CreateTrackViewModel(Track track) => new(track, PlayTrackAsync, ToggleLikeAsync, _likedTrackIds.Contains(track.Id), _api?.GetTrackCoverUri(track.Id).ToString());
    private async Task<IReadOnlyList<CollectionViewModel>> LoadPlaylistSummariesAsync(
        IReadOnlyList<Playlist> playlists, CancellationToken cancellationToken, List<Exception>? errors = null)
    {
        var summaries = new List<CollectionViewModel>(playlists.Count);
        foreach (var batch in playlists.Chunk(4))
        {
            var results = await Task.WhenAll(batch.Select(playlist => TryLoadAsync(async () =>
            {
                var tracks = await _api!.GetPlaylistTracksAsync(playlist.Id, 1, 1, cancellationToken);
                if (tracks.TotalItemCount < 0) throw new InvalidDataException("The Musify API returned an invalid playlist song count.");
                return new CollectionViewModel(playlist.Name, playlist.Description, tracks.TotalItemCount,
                    OpenCollectionAsync, PlayCollectionAsync, playlist: playlist, coverUrl: _api.GetPlaylistCoverUri(playlist.Id).ToString());
            }, cancellationToken)));
            foreach (var result in results)
            {
                if (result.Error is null) summaries.Add(result.Value!);
                else if (errors is null) throw result.Error;
                else errors.Add(result.Error);
            }
        }
        return summaries;
    }

    private static async Task<LoadOutcome<T>> TryLoadAsync<T>(Func<Task<T>> load, CancellationToken cancellationToken)
    {
        try { return new LoadOutcome<T>(await load(), null); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) { return new LoadOutcome<T>(default, exception); }
    }

    private sealed record LoadOutcome<T>(T? Value, Exception? Error);

    private CollectionViewModel CreateAlbumViewModel(Album album) => new(album.Title, album.Description, album.TrackCount,
        OpenCollectionAsync, PlayCollectionAsync, album: album, coverUrl: _api?.GetAlbumCoverUri(album.Id).ToString(),
        artistName: ProfileUser?.Id == album.OwnerUserId ? ProfileUser.Name : _authentication?.CurrentUser?.Id == album.OwnerUserId ? AccountName : null);

    private IEnumerable<TrackViewModel> AllLoadedTrackViewModels() =>
        ExploreTracks.Concat(RecentTracks).Concat(FavoriteTracks).Concat(MyTracks).Concat(Search.Tracks)
        .Concat(ProfileTracks).Concat(Queue).Concat(SelectedCollection?.Tracks ?? [])
            .Concat(Collections.Concat(ProfileAlbums).Concat(ProfilePlaylists).SelectMany(collection => collection.Tracks));

    private async Task ToggleLikeAsync(TrackViewModel track)
    {
        ClearError();
        var generation = Volatile.Read(ref _privateDataGeneration);
        await RunLoadingAsync(async token =>
        {
            EnsureSignedIn();
            var isLiked = await _api!.ToggleLikeAsync(track.Id, token);
            if (generation != Volatile.Read(ref _privateDataGeneration) || _authentication?.CurrentUser is null) return;
            if (isLiked)
            {
                _likedTrackIds.Add(track.Id);
                foreach (var item in AllLoadedTrackViewModels().Where(item => item.Id == track.Id)) item.IsLiked = true;
                if (!FavoriteTracks.Any(item => item.Id == track.Id)) FavoriteTracks.Add(track);
            }
            else
            {
                _likedTrackIds.Remove(track.Id);
                foreach (var item in AllLoadedTrackViewModels().Where(item => item.Id == track.Id)) item.IsLiked = false;
                RemoveById(FavoriteTracks, track.Id);
            }
        });
    }

    private async Task PlayTrackAsync(TrackViewModel track)
    {
        if (!track.CanPlay) return;
        if (_remoteQueue is not null && IsSignedIn)
        {
            await StartRemotePlaybackAsync(new TrackPlaybackContext(track.Id), new TrackPlaybackStart(track.Id));
            return;
        }
        _queue.Clear();
        if (!IsSignedIn)
        {
            _queue.Add(track);
            _queueIndex = 0;
            Replace(Queue, _queue);
            PreviousCommand.NotifyCanExecuteChanged();
            NextCommand.NotifyCanExecuteChanged();
            await StartTrackAsync(track);
            return;
        }
        var source = new[] { Search.Tracks, ExploreTracks, RecentTracks, FavoriteTracks, MyTracks }
            .Select(collection => collection.AsEnumerable())
            .Concat(SelectedCollection is null ? [] : [SelectedCollection.Tracks.AsEnumerable()])
            .FirstOrDefault(items => items.Any(item => ReferenceEquals(item, track)));
        var playableSource = source?.Where(item => item.CanPlay);
        _queue.AddRange(playableSource ?? [track]);
        _queueIndex = _queue.FindIndex(item => item.Id == track.Id);
        if (_queueIndex < 0)
        {
            _queue.Add(track);
            _queueIndex = _queue.Count - 1;
        }
        Replace(Queue, _queue);
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        await StartTrackAsync(track);
    }

    private async Task PlayTracksAsync(IReadOnlyList<TrackViewModel> tracks)
    {
        var playableTracks = tracks.Where(track => track.CanPlay).ToList();
        if (playableTracks.Count == 0) return;
        _queue.Clear();
        if (IsSignedIn) _queue.AddRange(playableTracks);
        else _queue.Add(playableTracks[0]);
        _queueIndex = 0;
        Replace(Queue, _queue);
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        await StartTrackAsync(_queue[0]);
    }

    private async Task StartTrackAsync(TrackViewModel track, double startPositionSeconds = 0, bool shouldPlay = true, CancellationToken cancellationToken = default)
    {
        if (!track.CanPlay) return;
        if (_remoteQueue is not null && IsSignedIn && !_remoteQueue.OwnsPlayback) return;
        _preparedPlaybackEntryId = null;
        var requestId = Interlocked.Increment(ref _playbackRequestId);
        var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var previousCancellation = Interlocked.Exchange(ref _playbackCancellation, requestCancellation);
        CancelPlaybackSource(previousCancellation);
        ClearError();
        CurrentTrack = track;
        try
        {
            await FlushListenProgressAsync();
            if (requestId != Volatile.Read(ref _playbackRequestId)) return;
            _playback.Stop();
            var stream = await _api!.GetTrackStreamAsync(track.Id, requestCancellation.Token);
            if (requestId != Volatile.Read(ref _playbackRequestId)) return;
            var uri = BuildStreamUri(stream);
            _listenTracker?.Begin(stream.ListenId);
            await _playback.PlayAsync(uri, stream.PreviewDurationSeconds, requestCancellation.Token);
            if (startPositionSeconds > 0) _playback.Seek(startPositionSeconds);
            if (!shouldPlay) _playback.Pause();
            _preparedPlaybackEntryId = track.QueueEntryId;
        }
        catch (OperationCanceledException) when (requestCancellation.IsCancellationRequested) { }
        catch (Exception exception)
        {
            if (requestId == Volatile.Read(ref _playbackRequestId))
            {
                _preparedPlaybackEntryId = null;
                SetError(exception);
            }
        }
        finally
        {
            Interlocked.CompareExchange(ref _playbackCancellation, null, requestCancellation);
            requestCancellation.Dispose();
        }
    }

    private async Task TogglePlaybackAsync()
    {
        var currentTrack = CurrentTrack;
        if (currentTrack is null) return;
        if (_remoteQueue is not null && IsSignedIn)
        {
            if (!_remoteQueue.OwnsPlayback || _remoteQueue.Snapshot?.State.CurrentEntryId is not { } entryId) return;
            var shouldPlay = !IsPlaying;
            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new SetPlayingPlaybackOperation(entryId, shouldPlay), token)) return;
                if (shouldPlay && _preparedPlaybackEntryId != entryId)
                {
                    var resumePosition = _remoteQueue.Snapshot?.State.PositionSeconds ?? PositionSeconds;
                    if (resumePosition >= Math.Max(0, currentTrack.Track.Duration - 0.25)) resumePosition = 0;
                    await StartTrackAsync(currentTrack, resumePosition, true, token);
                }
                else if (shouldPlay) _playback.Resume();
                else { _playback.Pause(); _ = FlushListenProgressAsync(); }
            });
            return;
        }
        if (IsPlaying) { _playback.Pause(); _ = FlushListenProgressAsync(); }
        else if (PositionSeconds > 0) _playback.Resume();
        else await PlayTrackAsync(currentTrack);
    }

    private async Task ToggleShuffleAsync()
    {
        if (_remoteQueue is null) { IsShuffle = !IsShuffle; return; }
        if (!_remoteQueue.OwnsPlayback) return;
        await RunLoadingAsync(async token =>
        {
            var change = new ShufflePlaybackSetting(!IsShuffle);
            await ExecuteRemoteOperationAsync(new SettingsPlaybackOperation([change]), token);
        });
    }

    private async Task ToggleRepeatAsync()
    {
        if (_remoteQueue is null) { IsRepeat = !IsRepeat; return; }
        if (!_remoteQueue.OwnsPlayback) return;
        await RunLoadingAsync(async token =>
        {
            var change = new RepeatPlaybackSetting(IsRepeat ? PlaybackRepeatMode.Off : PlaybackRepeatMode.Track);
            await ExecuteRemoteOperationAsync(new SettingsPlaybackOperation([change]), token);
        });
    }

    private async Task StartRemotePlaybackAsync(PlaybackContext context, PlaybackStart start)
    {
        if (_remoteQueue is null) return;
        var activeDeviceId = _remoteQueue.Snapshot?.State.ActiveDeviceId;
        if (!_remoteQueue.OwnsPlayback && activeDeviceId is not null)
        {
            SetError(new InvalidOperationException("Playback is active on another device. Take over playback before starting a track here."));
            return;
        }

        await RunLoadingAsync(async token =>
        {
            if (!await ExecuteRemoteOperationAsync(new StartPlaybackOperation(context, start, IsShuffle), token)) return;
            var snapshot = _remoteQueue.Snapshot;
            if (snapshot is null) return;
            ApplyRemoteSnapshot(snapshot);
            if (!_remoteQueue.OwnsPlayback)
            {
                SetError(new InvalidOperationException("This device did not become the active playback device."));
                return;
            }
            await StartRemoteSnapshotCurrentAsync(snapshot, token, startAtBeginning: true);
        });
    }

    private async Task TakeOverPlaybackAsync()
    {
        if (_remoteQueue is null) return;
        await RunLoadingAsync(async token =>
        {
            if (!await ExecuteRemoteOperationAsync(new TakeOverPlaybackOperation(), token)) return;
            var snapshot = _remoteQueue.Snapshot;
            if (snapshot is null) return;
            ApplyRemoteSnapshot(snapshot);
            if (_remoteQueue.OwnsPlayback)
                await StartRemoteSnapshotCurrentAsync(snapshot, token, startAtBeginning: false);
        });
    }

    private async Task SelectRemoteQueueEntryAsync(Guid entryId)
    {
        if (_remoteQueue is null || !_remoteQueue.OwnsPlayback) return;
        await RunLoadingAsync(async token =>
        {
            if (!await ExecuteRemoteOperationAsync(new SelectPlaybackOperation(entryId), token)) return;
            var snapshot = _remoteQueue.Snapshot;
            if (snapshot is null) return;
            ApplyRemoteSnapshot(snapshot);
            await StartRemoteSnapshotCurrentAsync(snapshot, token, startAtBeginning: true);
        });
    }

    private async Task RemoveQueueEntryAsync(TrackViewModel track)
    {
        if (_remoteQueue is null || !_remoteQueue.OwnsPlayback || track.QueueEntryId is not { } entryId) return;
        await RunLoadingAsync(async token =>
        {
            var previousCurrent = _remoteQueue.Snapshot?.State.CurrentEntryId;
            if (!await ExecuteRemoteOperationAsync(new RemovePlaybackOperation(entryId), token)) return;
            var snapshot = _remoteQueue.Snapshot;
            if (snapshot is null) return;
            ApplyRemoteSnapshot(snapshot);
            if (snapshot.State.CurrentEntryId != previousCurrent)
                await StartRemoteSnapshotCurrentAsync(snapshot, token, startAtBeginning: true);
        });
    }

    private async Task MoveQueueEntryAsync(QueueEntryMoveRequest request)
    {
        if (_remoteQueue is null || !_remoteQueue.OwnsPlayback) return;
        await RunLoadingAsync(async token =>
        {
            if (!await ExecuteRemoteOperationAsync(new MovePlaybackOperation(request.EntryId, request.BeforeEntryId), token)) return;
            if (_remoteQueue.Snapshot is { } snapshot) ApplyRemoteSnapshot(snapshot);
        });
    }

    private async Task StartRemoteSnapshotCurrentAsync(PlaybackSnapshot? snapshot, CancellationToken cancellationToken, bool startAtBeginning = true)
    {
        if (snapshot?.State.CurrentEntryId is not { } entryId)
        {
            _preparedPlaybackEntryId = null;
            _playback.Stop();
            _listenTracker?.Interrupt();
            return;
        }
        var track = Queue.FirstOrDefault(item => item.QueueEntryId == entryId);
        if (track is null) return;
        if (!snapshot.State.IsPlaying)
        {
            _preparedPlaybackEntryId = null;
            _playback.Stop();
            IsPlaying = false;
            DurationSeconds = track.Track.Duration;
            PositionSeconds = Math.Clamp(snapshot.State.PositionSeconds, 0, DurationSeconds);
            _seekPositionSeconds = PositionSeconds;
            OnPropertyChanged(nameof(DurationText));
            OnPropertyChanged(nameof(PositionText));
            OnPropertyChanged(nameof(SeekPositionSeconds));
            return;
        }
        var position = startAtBeginning ? 0 : snapshot.State.PositionSeconds;
        await StartTrackAsync(track, position, shouldPlay: true, cancellationToken: cancellationToken);
    }

    private void StartRemotePolling(CancellationToken cancellationToken)
    {
        if (_remoteQueue is null) return;
        _remotePollingCancellation?.Cancel();
        _remotePollingCancellation?.Dispose();
        _remotePollingCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _remotePollingTask = _remoteQueue.StartPollingAsync(TimeSpan.FromSeconds(5), _remotePollingCancellation.Token);
    }

    private async Task<bool> ExecuteRemoteOperationAsync(PlaybackOperation operation, CancellationToken cancellationToken)
    {
        if (_remoteQueue is null) return false;
        if (await _remoteQueue.ExecuteAsync(operation, cancellationToken)) return true;
        SetError(new InvalidOperationException("The remote playback queue changed. Refresh it and try again."));
        return false;
    }

    private static bool TryGetPlaybackContext(CollectionViewModel collection, out PlaybackContext context)
    {
        if (collection.Playlist is { } playlist) { context = new PlaylistPlaybackContext(playlist.Id); return true; }
        if (collection.Album is { } album) { context = new AlbumPlaybackContext(album.Id); return true; }
        if (collection.Mix is { } mix) { context = new MixPlaybackContext(mix.Id); return true; }
        context = new SelectionPlaybackContext(collection.Tracks.Where(track => track.CanPlay).Select(track => track.Id).ToArray());
        return collection.Tracks.Any(track => track.CanPlay);
    }

    private TrackViewModel CreateQueueTrackViewModel(PlaybackQueueEntry entry, PlaybackTrack track) =>
        new(new Track(track.Id, track.Title, track.Artist, "Completed", track.DurationSeconds, 0, DateTime.UnixEpoch,
                DateTime.UnixEpoch, track.ArtistUserId ?? string.Empty, [], false),
            PlayTrackAsync, ToggleLikeAsync, _likedTrackIds.Contains(track.Id), _api?.GetTrackCoverUri(track.Id).ToString(),
            entry.Id, SelectRemoteQueueEntryAsync, () => CanControlPlayback);

    private void OnRemoteSnapshotChanged(PlaybackSnapshot snapshot)
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        _uiDispatcher.Post(() =>
        {
            if (generation != Volatile.Read(ref _privateDataGeneration) || !IsSignedIn) return;
            ApplyRemoteSnapshot(snapshot);
        });
    }

    private void ApplyRemoteSnapshot(PlaybackSnapshot snapshot)
    {
        if (_remoteQueue is null) return;
        if (snapshot.Version <= _appliedRemoteVersion) return;
        _appliedRemoteVersion = snapshot.Version;
        var tracks = snapshot.Tracks.GroupBy(track => track.Id).ToDictionary(group => group.Key, group => group.First());
        var queueTracks = snapshot.State.Items
            .Where(entry => tracks.ContainsKey(entry.TrackId))
            .Select(entry => CreateQueueTrackViewModel(entry, tracks[entry.TrackId]))
            .ToList();
        _queue.Clear();
        _queue.AddRange(queueTracks);
        Replace(Queue, queueTracks);
        _queueIndex = snapshot.State.CurrentEntryId is { } currentId
            ? _queue.FindIndex(item => item.QueueEntryId == currentId)
            : -1;
        CurrentTrack = _queueIndex >= 0 ? _queue[_queueIndex] : null;
        var positionChanged = _lastRemoteEntryId != snapshot.State.CurrentEntryId || _lastRemotePositionRevision != snapshot.State.PositionRevision;
        _lastRemoteEntryId = snapshot.State.CurrentEntryId;
        _lastRemotePositionRevision = snapshot.State.PositionRevision;
        if (CurrentTrack is null)
        {
            DurationSeconds = 0;
            PositionSeconds = 0;
            _seekPositionSeconds = 0;
        }
        else
        {
            DurationSeconds = CurrentTrack.Track.Duration;
            if (positionChanged)
            {
                PositionSeconds = Math.Clamp(snapshot.State.PositionSeconds, 0, DurationSeconds);
                _seekPositionSeconds = PositionSeconds;
                if (_remoteQueue.OwnsPlayback && _preparedPlaybackEntryId == snapshot.State.CurrentEntryId)
                    _playback.Seek(PositionSeconds);
            }
        }
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(SeekPositionSeconds));
        IsShuffle = snapshot.State.Shuffle;
        IsRepeat = snapshot.State.Repeat != PlaybackRepeatMode.Off;
        OnPropertyChanged(nameof(IsPlaybackOwnedByThisDevice));
        OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
        OnPropertyChanged(nameof(CanSeek));
        SeekCommand.NotifyCanExecuteChanged();
        TakeOverPlaybackCommand.NotifyCanExecuteChanged();
        RemoveQueueEntryCommand.NotifyCanExecuteChanged();
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        ToggleShuffleCommand.NotifyCanExecuteChanged();
        ToggleRepeatCommand.NotifyCanExecuteChanged();
        PlayPauseCommand.NotifyCanExecuteChanged();
        if (!_remoteQueue.OwnsPlayback)
        {
            CancelCurrentPlayback();
            _preparedPlaybackEntryId = null;
            Interlocked.Increment(ref _playbackRequestId);
            _playback.Stop();
            IsPlaying = false;
        }
    }

    private void OnRemoteQueueError(Exception exception)
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        _uiDispatcher.Post(() =>
        {
            if (generation == Volatile.Read(ref _privateDataGeneration)) SetError(exception);
        });
    }

    private async Task CheckpointRemotePlaybackAsync(RemoteQueueClient remoteQueue, Guid entryId, MediaPlaybackState state)
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        try { await remoteQueue.CheckpointAsync(entryId, state.PositionSeconds, state.IsPlaying); }
        catch (Exception exception)
        {
            _uiDispatcher.Post(() =>
            {
                if (generation == Volatile.Read(ref _privateDataGeneration)) SetError(exception);
            });
        }
    }

    private void OnRemoteSessionReset()
    {
        Interlocked.Increment(ref _privateDataGeneration);
        _uiDispatcher.Post(() =>
        {
            CancelCurrentPlayback();
            _preparedPlaybackEntryId = null;
            Interlocked.Increment(ref _playbackRequestId);
            _playback.Stop();
            IsPlaying = false;
            CurrentTrack = null;
            _queue.Clear();
            Clear(Queue);
            _queueIndex = -1;
            _appliedRemoteVersion = -1;
            _lastRemotePositionRevision = -1;
            _lastRemoteEntryId = null;
            OnPropertyChanged(nameof(IsPlaybackOwnedByThisDevice));
            OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
            OnPropertyChanged(nameof(CanSeek));
            SeekCommand.NotifyCanExecuteChanged();
            PreviousCommand.NotifyCanExecuteChanged();
            NextCommand.NotifyCanExecuteChanged();
            TakeOverPlaybackCommand.NotifyCanExecuteChanged();
            RemoveQueueEntryCommand.NotifyCanExecuteChanged();
            PlayPauseCommand.NotifyCanExecuteChanged();
        });
    }

    private async Task PlayPreviousAsync()
    {
        if (!IsSignedIn || _queue.Count == 0) return;
        if (_remoteQueue is not null)
        {
            if (!_remoteQueue.OwnsPlayback) return;
            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new PreviousPlaybackOperation(), token)) return;
                await StartRemoteSnapshotCurrentAsync(_remoteQueue.Snapshot, token);
            });
            return;
        }
        _queueIndex = Math.Max(0, _queueIndex - 1);
        await StartTrackAsync(_queue[_queueIndex]);
    }

    private async Task PlayNextAsync()
    {
        if (!IsSignedIn || _queue.Count == 0) return;
        if (_remoteQueue is not null)
        {
            if (!_remoteQueue.OwnsPlayback || _remoteQueue.Snapshot?.State.CurrentEntryId is not { } currentEntryId) return;
            await RunLoadingAsync(async token =>
            {
                var previousEntryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!await ExecuteRemoteOperationAsync(new NextPlaybackOperation(currentEntryId), token)) return;
                var snapshot = _remoteQueue.Snapshot;
                if (snapshot is not null && snapshot.State.CurrentEntryId == previousEntryId && !snapshot.State.IsPlaying)
                {
                    _preparedPlaybackEntryId = null;
                    _playback.Stop();
                    return;
                }
                await StartRemoteSnapshotCurrentAsync(snapshot, token);
            });
            return;
        }
        if (_queueIndex >= _queue.Count - 1 && !IsRepeat)
        {
            _playback.Stop();
            _listenTracker?.Interrupt();
            return;
        }

        if (IsShuffle && _queue.Count > 1)
        {
            var candidates = Enumerable.Range(0, _queue.Count).Where(index => index != _queueIndex).ToArray();
            _queueIndex = candidates[Random.Shared.Next(candidates.Length)];
        }
        else
        {
            _queueIndex = (_queueIndex + 1) % _queue.Count;
        }
        await StartTrackAsync(_queue[_queueIndex]);
    }

    private async void OnPlaybackEnded()
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        try
        {
            await FlushListenProgressAsync();
            if (!IsSignedIn)
            {
                _playback.Stop();
                _listenTracker?.Interrupt();
                return;
            }
            if (_remoteQueue is not null)
            {
                if (!_remoteQueue.OwnsPlayback || _remoteQueue.Snapshot?.State.CurrentEntryId is not { } currentEntryId) return;
                var previousEntryId = currentEntryId;
                if (!await ExecuteRemoteOperationAsync(new EndedPlaybackOperation(currentEntryId), CancellationToken.None)) return;
                var snapshot = _remoteQueue.Snapshot;
                if (snapshot?.State.CurrentEntryId == previousEntryId && !snapshot.State.IsPlaying)
                {
                    _preparedPlaybackEntryId = null;
                    _playback.Stop();
                    return;
                }
                await StartRemoteSnapshotCurrentAsync(snapshot, CancellationToken.None);
                return;
            }
            await PlayNextAsync();
        }
        catch (Exception exception)
        {
            if (generation == Volatile.Read(ref _privateDataGeneration)) SetError(exception);
        }
    }

    private void OnPlaybackStateChanged(MediaPlaybackState state)
    {
        _listenTracker?.Observe(state);
        IsPlaying = state.IsPlaying;
        PositionSeconds = state.PositionSeconds;
        _seekPositionSeconds = state.PositionSeconds;
        OnPropertyChanged(nameof(SeekPositionSeconds));
        OnPropertyChanged(nameof(PositionText));
        DurationSeconds = state.DurationSeconds;
        OnPropertyChanged(nameof(DurationText));
        if (!string.IsNullOrWhiteSpace(state.Error))
        {
            ErrorMessage = state.Error;
            OnPropertyChanged(nameof(HasError));
        }
        if (_remoteQueue is { OwnsPlayback: true } remoteQueue && IsSignedIn && remoteQueue.Snapshot?.State.CurrentEntryId is { } entryId &&
            (!state.IsPlaying || DateTimeOffset.UtcNow - _lastRemoteCheckpoint >= TimeSpan.FromSeconds(5)))
        {
            _lastRemoteCheckpoint = DateTimeOffset.UtcNow;
            _ = CheckpointRemotePlaybackAsync(remoteQueue, entryId, state);
        }
    }

    private void OnCurrentUserChanged(object? sender, EventArgs eventArgs)
    {
        Interlocked.Increment(ref _privateDataGeneration);
        var signInFlow = Volatile.Read(ref _isSigningIn);
        _uiDispatcher.Post(() => HandleCurrentUserChanged(signInFlow));
    }

    private void HandleCurrentUserChanged(bool signInFlow)
    {
        NotifyAccountProperties();
        if (_authentication?.CurrentUser is null)
        {
            _ = ClearPrivateSessionAsync();
        }
        else if (!signInFlow && _currentUserId is not null && _currentUserId != _authentication.CurrentUser.Id)
        {
            _ = ResetForAccountChangeAsync();
        }
        else if (!signInFlow && _currentUserId is null)
        {
            _ = InitializeAsync();
        }
    }

    private async Task ResetForAccountChangeAsync()
    {
        await ClearPrivateSessionAsync();
        if (_authentication?.CurrentUser is not null) await InitializeAsync();
    }

    private async Task ClearPrivateSessionAsync()
    {
        Interlocked.Increment(ref _profileRequestId);
        _remotePollingCancellation?.Cancel();
        if (_listenTracker is not null) await _listenTracker.ResetAsync();
        CancelCurrentPlayback();
        _playback.Stop();
        Interlocked.Increment(ref _playbackRequestId);
        _currentUserId = null;
        SetListeningStatsAvailable(false);
        IsShuffle = false;
        IsRepeat = false;
        var previousCollection = SelectedCollection;
        CurrentTrack = null;
        SelectedCollection = null;
        _queue.Clear();
        Clear(Queue);
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        _likedTrackIds.Clear();
        foreach (var track in ExploreTracks.Concat(Search.Tracks).Concat(RecentTracks).Concat(MyTracks).Concat(FavoriteTracks).Concat(ProfileTracks).Concat(Queue).Concat(previousCollection?.Tracks ?? []))
            track.IsLiked = false;
        Clear(FavoriteTracks);
        Clear(MyTracks);
        Clear(Playlists);
        Clear(HomePlaylists);
        Clear(Albums);
        Clear(Collections);
        Clear(Mixes);
        Clear(RecentTracks);
        Clear(ProfileTracks);
        Clear(ProfileAlbums);
        Clear(ProfilePlaylists);
        ProfileUser = null;
        IsFollowingProfile = false;
        OnPropertyChanged(nameof(HasRecentTracks));
    }

    private async Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
    {
        var generation = Volatile.Read(ref _privateDataGeneration);
        using var operationCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = operationCancellation.Token;
        var operationDepth = Interlocked.Increment(ref _loadingCount);
        if (operationDepth == 1) ClearError();
        IsLoading = true;
        try
        {
            await action(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception)
        {
            if (generation == Volatile.Read(ref _privateDataGeneration)) SetError(exception);
        }
        finally { IsLoading = Interlocked.Decrement(ref _loadingCount) > 0; }
    }

    private async Task FlushListenProgressAsync()
    {
        if (_listenTracker is null) return;
        await _listenTracker.FlushAsync();
    }

    private void CancelCurrentPlayback() => CancelPlaybackSource(Interlocked.Exchange(ref _playbackCancellation, null));

    private static void CancelPlaybackSource(CancellationTokenSource? cancellation)
    {
        if (cancellation is null) return;
        try { cancellation.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private async Task DisposeCoreAsync()
    {
        Interlocked.Increment(ref _privateDataGeneration);
        Interlocked.Increment(ref _profileRequestId);
        Interlocked.Increment(ref _playbackRequestId);
        CancelCurrentPlayback();
        _playback.StateChanged -= OnPlaybackStateChanged;
        _playback.Ended -= OnPlaybackEnded;
        if (_authentication is not null) _authentication.CurrentUserChanged -= OnCurrentUserChanged;
        if (_remoteQueue is not null)
        {
            _remoteQueue.SnapshotChanged -= OnRemoteSnapshotChanged;
            _remoteQueue.Error -= OnRemoteQueueError;
            _remoteQueue.SessionReset -= OnRemoteSessionReset;
        }
        _remotePollingCancellation?.Cancel();
        if (_remotePollingTask is not null)
        {
            try { await _remotePollingTask; }
            catch (OperationCanceledException) { }
        }
        _remotePollingCancellation?.Dispose();
        _playback.Stop();
        try { await FlushListenProgressAsync(); }
        finally
        {
            _playback.Dispose();
            if (_remoteQueue is not null) await _remoteQueue.DisposeAsync();
        }
    }

    private static Uri BuildStreamUri(TrackStream stream)
    {
        var builder = new UriBuilder(stream.ManifestUrl);
        var query = builder.Query.TrimStart('?');
        builder.Query = string.IsNullOrEmpty(query)
            ? $"t={Uri.EscapeDataString(stream.Ticket)}"
            : $"{query}&t={Uri.EscapeDataString(stream.Ticket)}";
        return builder.Uri;
    }

    [MemberNotNull(nameof(_api))]
    private void EnsureSignedIn()
    {
        if (_api is null) throw new InvalidOperationException("Musify service configuration is missing.");
        if (_authentication?.CurrentUser is null || string.IsNullOrEmpty(_currentUserId))
            throw new InvalidOperationException("Sign in to use this feature.");
    }

    private void NotifyAccountProperties()
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(Initials));
        OnPropertyChanged(nameof(IsAnonymousHome));
        OnPropertyChanged(nameof(IsSignedIn));
        OnPropertyChanged(nameof(CurrentAccountId));
        OnPropertyChanged(nameof(IsAuthenticated));
        OnPropertyChanged(nameof(CanLike));
        OnPropertyChanged(nameof(AccountName));
        OnPropertyChanged(nameof(CanSignIn));
        OnPropertyChanged(nameof(IsPlaybackOwnedByThisDevice));
        OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
        OnPropertyChanged(nameof(CanSeek));
        SeekCommand.NotifyCanExecuteChanged();
        PlayPauseCommand.NotifyCanExecuteChanged();
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        ToggleShuffleCommand.NotifyCanExecuteChanged();
        ToggleRepeatCommand.NotifyCanExecuteChanged();
    }

    private void SetListeningStatsAvailable(bool isAvailable)
    {
        var hasChanged = _hasListeningStats != isAvailable;
        _hasListeningStats = isAvailable;
        if (hasChanged) OnPropertyChanged(nameof(HasListeningStats));
        NotifyHomePresentation();
    }

    private void NotifyHomePresentation()
    {
        OnPropertyChanged(nameof(HasHomeContent));
        OnPropertyChanged(nameof(HomeNewSongsText));
        OnPropertyChanged(nameof(HomeListeningTimeText));
        OnPropertyChanged(nameof(HomeStreakText));
        ListenNowCommand.NotifyCanExecuteChanged();
    }

    private async Task ListenNowAsync()
    {
        if (RecentTracks.Count > 0)
        {
            if (_remoteQueue is not null && IsSignedIn)
                await StartRemotePlaybackAsync(new SelectionPlaybackContext(RecentTracks.Select(track => track.Id).ToArray()), new BeginningPlaybackStart());
            else
                await PlayTracksAsync(RecentTracks.ToArray());
            return;
        }

        var mix = Mixes.FirstOrDefault(collection => collection.Mix?.ItemCount > 0);
        if (mix is not null) await PlayCollectionAsync(mix);
    }

    private async Task PlayFavoritesAsync()
    {
        if (_remoteQueue is not null && IsSignedIn)
            await StartRemotePlaybackAsync(new FavoritesPlaybackContext(), new BeginningPlaybackStart());
        else
            await PlayTracksAsync(FavoriteTracks.ToArray());
    }

    private static string FormatTime(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"m\:ss");

    private static async Task<IReadOnlyList<T>> FetchAllPagesAsync<T>(Func<int, Task<Page<T>>> fetch)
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
            if (!page.HasNextPage) return items;
            pageNumber++;
        }
        throw new InvalidDataException("The Musify API returned more than 1000 pages.");
    }

    private void ClearError()
    {
        ErrorMessage = string.Empty;
        OnPropertyChanged(nameof(HasError));
    }

    private void SetError(Exception exception)
    {
        ErrorMessage = exception.Message;
        OnPropertyChanged(nameof(HasError));
    }

    private static void Clear<T>(ObservableCollection<T> collection) => collection.Clear();

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items) collection.Add(item);
    }

    private static void Append<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        foreach (var item in items) collection.Add(item);
    }

    private static void RemoveById(ObservableCollection<TrackViewModel> collection, Guid id)
    {
        var item = collection.FirstOrDefault(track => track.Id == id);
        if (item is not null) collection.Remove(item);
    }
}


