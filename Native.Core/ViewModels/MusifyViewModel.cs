using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Features.Home;
using Native.Core.Features.Library;
using Native.Core.Features.Profile;
using Native.Core.Mvvm;
using Native.Core.Models;
using Native.Core.PlayBack;
using Native.Core.Services;
using Native.Core.State;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Native.Core.ViewModels;

public sealed class MusifyViewModel : ObservableObject, IDisposable, IAsyncDisposable
{
    private readonly MusifyApiClient? _api;
    private readonly SessionState _session;
    private readonly RemoteQueueClient? _remoteQueue;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly INavigationService _navigation;
    private readonly IMediaPlayback _playback;
    private readonly List<TrackViewModel> _queue = [];
    private int _loadingCount;
    private string _errorMessage = string.Empty;
    private bool _isLoading;
    private bool _isPlaying;
    private bool _isShuffle;
    private bool _isRepeat;
    private double _volume = 1;
    private double _positionSeconds;
    private double _seekPositionSeconds;
    private double _durationSeconds;
    private bool _hasMoreSearchResults;
    private bool _isSigningIn;
    private string? _loadedAccountId;
    private TrackViewModel? _currentTrack;
    private int _queueIndex = -1;
    private int _playbackRequestId;
    private readonly ListenTracker? _listenTracker;
    private CancellationTokenSource? _playbackCancellation;
    private Task? _disposeTask;
    private CancellationTokenSource? _remotePollingCancellation;
    private Task? _remotePollingTask;
    private DateTimeOffset _lastRemoteCheckpoint = DateTimeOffset.MinValue;
    private long _appliedRemoteVersion = -1;
    private long _lastRemotePositionRevision = -1;
    private Guid? _lastRemoteEntryId;
    private Guid? _preparedPlaybackEntryId;

    public MusifyViewModel(MusifyApiClient? api, IMediaPlayback playback, SessionState session, LibraryStore libraryStore,
        TrackLibraryService trackLibrary, PlaylistLibraryService playlistLibrary, AlbumLibraryService albumLibrary,
        RemoteQueueClient? remoteQueue = null, IUiDispatcher? uiDispatcher = null, INavigationService? navigation = null)
    {
        _api = api;
        _playback = playback;
        _session = session;
        _remoteQueue = remoteQueue;
        _uiDispatcher = uiDispatcher ?? new ImmediateUiDispatcher();
        _navigation = navigation ?? new NavigationService();
        if (_api is not null)
            _listenTracker = new ListenTracker((listenId, seconds) => _api!.RecordListeningProgressAsync(listenId, seconds), exception => SetError(exception));
        ProfileViewModel? profileViewModel = null;
        Library = new LibraryViewModel(_api, _session, libraryStore, trackLibrary, playlistLibrary, albumLibrary,
            _uiDispatcher, _navigation, RunLoadingAsync, SetError, ClearError, () => ErrorMessage, PlayTrackAsync, PlayCollectionAsync,
            ownerId => profileViewModel?.ProfileUser is { } user && user.Id == ownerId ? user.Name
                : _session.CurrentUser?.Id == ownerId ? AccountName : null,
            PlayFavoritesAsync,
            () => IsLoading);
        Search = new SearchViewModel(_api, _session, track => Library.CreateTrackViewModel(track), Library.CreateAlbumViewModel, SetError, ClearError);
        Profile = profileViewModel = new ProfileViewModel(_api, _session, _navigation, track => Library.CreateTrackViewModel(track), Library.CreateAlbumViewModel,
            (playlist, count) => Library.CreatePlaylistViewModel(playlist, count), RunLoadingAsync, ClearError, () => IsLoading, UpdateSearchFollowState);
        Search.UserProfileRequested += userId => _ = Profile.LoadUserProfileAsync(userId);
        SearchCommand = new AsyncRelayCommand(SearchAsync, () => !IsLoading && _api is not null);
        LoadMoreCommand = new AsyncRelayCommand(LoadMoreAsync, () => !IsLoading && _api is not null && _hasMoreSearchResults);
        RefreshCommand = new AsyncRelayCommand(() => RefreshAsync(), () => !IsLoading);
        SignInCommand = new AsyncRelayCommand(() => SignInAsync(), () => !IsLoading && CanSignIn);
        SignOutCommand = new AsyncRelayCommand(() => SignOutAsync(), () => !IsLoading && _session.IsConfigured);
        ExploreCommand = new RelayCommand(() => _navigation.Navigate(NativeRoute.Explore));
        Home = new HomeViewModel(_api, track => Library.CreateTrackViewModel(track), Library.OpenCollectionAsync, PlayCollectionAsync,
            PlayTracksAsync, StartRemotePlaybackAsync, _remoteQueue is not null, _session, SignInCommand, ExploreCommand);
        Library.PlaylistsChanged += OnLibraryPlaylistsChanged;
        OnLibraryPlaylistsChanged();
        PlayPauseCommand = new AsyncRelayCommand(TogglePlaybackAsync, () => CurrentTrack is not null && CanControlPlayback);
        PreviousCommand = new AsyncRelayCommand(PlayPreviousAsync, () => IsSignedIn && CanControlPlayback && _queue.Count > 0);
        NextCommand = new AsyncRelayCommand(PlayNextAsync, () => IsSignedIn && CanControlPlayback && _queue.Count > 0);
        ToggleShuffleCommand = new AsyncRelayCommand(ToggleShuffleAsync, () => IsSignedIn && CanControlPlayback);
        ToggleRepeatCommand = new AsyncRelayCommand(ToggleRepeatAsync, () => IsSignedIn && CanControlPlayback);
        SeekCommand = new AsyncRelayCommand(() => SeekAsync(SeekPositionSeconds), () => CanSeek);
        TakeOverPlaybackCommand = new AsyncRelayCommand(TakeOverPlaybackAsync, () => IsSignedIn && _remoteQueue is not null && IsPlayingOnAnotherDevice);
        RemoveQueueEntryCommand = new AsyncParameterCommand<TrackViewModel>(RemoveQueueEntryAsync, track => track.QueueEntryId is not null && CanControlPlayback);
        MoveQueueEntryCommand = new AsyncParameterCommand<QueueEntryMoveRequest>(MoveQueueEntryAsync, _ => CanControlPlayback);

        _playback.StateChanged += OnPlaybackStateChanged;
        _playback.Ended += OnPlaybackEnded;
        _session.Changed += OnSessionChanged;
        if (_remoteQueue is not null)
        {
            _remoteQueue.SnapshotChanged += OnRemoteSnapshotChanged;
            _remoteQueue.Error += OnRemoteQueueError;
            _remoteQueue.SessionReset += OnRemoteSessionReset;
        }
        ExploreTracks.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasExploreTracks));
    }

    public LibraryViewModel Library { get; }
    public HomeViewModel Home { get; }
    public ObservableCollection<TrackViewModel> ExploreTracks { get; } = [];
    public ObservableCollection<TrackViewModel> Queue { get; } = [];
    public string DisplayName => _session.CurrentUser?.Name ?? string.Empty;
    public string Initials => string.Concat(DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(part => char.ToUpperInvariant(part[0])));

    public string SearchText { get => Search.Query; set { Search.Query = value; OnPropertyChanged(); } }
    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (!SetProperty(ref _errorMessage, value)) return;
            OnPropertyChanged(nameof(HasError));
            Library.NotifyErrorChanged();
        }
    }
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
                Library.NotifyApplicationLoadingChanged();
                Profile.NotifyApplicationLoadingChanged();
                OnPropertyChanged(nameof(IsBusy));
            }
        }
    }
    public bool HasExploreTracks => ExploreTracks.Count > 0;
    public bool IsBusy => IsLoading;
    public bool IsSignedIn => _session.CurrentUser is not null;
    public string? CurrentAccountId => _session.AccountId;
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
    public bool CanSignIn => _session.IsConfigured;
    public string AccountName => _session.CurrentUser?.Name ?? (_session.IsConfigured ? "Not signed in" : "Sign in unavailable");
    public string PlaybackActionText => IsPlaying ? "Pause" : "Play";
    public SearchViewModel Search { get; }
    public ProfileViewModel Profile { get; }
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
    public IReadOnlyList<TrackViewModel> CurrentQueue => _queue;

    public AsyncRelayCommand SearchCommand { get; }
    public AsyncRelayCommand LoadMoreCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand SignInCommand { get; }
    public AsyncRelayCommand SignOutCommand { get; }
    public RelayCommand ExploreCommand { get; }
    public AsyncRelayCommand PlayPauseCommand { get; }
    public AsyncRelayCommand PreviousCommand { get; }
    public AsyncRelayCommand NextCommand { get; }
    public AsyncRelayCommand ToggleShuffleCommand { get; }
    public AsyncRelayCommand ToggleRepeatCommand { get; }
    public AsyncRelayCommand SeekCommand { get; }
    public AsyncRelayCommand TakeOverPlaybackCommand { get; }
    public AsyncParameterCommand<TrackViewModel> RemoveQueueEntryCommand { get; }
    public AsyncParameterCommand<QueueEntryMoveRequest> MoveQueueEntryCommand { get; }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_api is null) return;
        ClearError();
        var privateDataLoadErrors = new List<Exception>();
        HomeLoadRequest? homeLoadRequest = null;
        await RunLoadingAsync(async token =>
        {
            if (_session.IsConfigured && _session.CurrentUser is null && !Volatile.Read(ref _isSigningIn))
            {
                // Redeems the saved refresh token once. Marked as a sign-in flow so the resulting user change does not start a second load.
                Volatile.Write(ref _isSigningIn, true);
                try { await _session.RestoreSessionAsync(token); }
                finally { Volatile.Write(ref _isSigningIn, false); }
            }

            using var lease = _session.Capture(token);
            if (lease.User is { } currentUser)
            {
                _loadedAccountId = currentUser.Id;
                homeLoadRequest = Home.BeginLoad(lease);
                if (_remoteQueue is not null)
                {
                    try
                    {
                        var snapshot = await _remoteQueue.RestoreAsync(lease.Token);
                        lease.ThrowIfStale();
                        ApplyRemoteSnapshot(snapshot);
                        StartRemotePolling(lease.Token);
                    }
                    catch (OperationCanceledException) when (lease.Token.IsCancellationRequested) { throw; }
                    catch (Exception exception) { SetError(exception); }
                }
                var libraryError = await Library.RefreshAsync(lease);
                if (libraryError is not null) privateDataLoadErrors.Add(libraryError);
                if (!lease.IsCurrent) return;
                var mixesError = await Home.LoadMixesAsync(homeLoadRequest.Value, lease);
                if (!lease.IsCurrent) return;
                if (mixesError is not null) privateDataLoadErrors.Add(mixesError);
            }
            else
            {
                _loadedAccountId = null;
                Home.ClearForAnonymousInitialization();
                var libraryError = await Library.RefreshAsync(lease);
                if (libraryError is not null) privateDataLoadErrors.Add(libraryError);
            }

            await Search.LoadGenresAsync();
            await Search.SearchAsync();
            Replace(ExploreTracks, Search.Tracks);
            _hasMoreSearchResults = Search.HasMoreTracks;
            LoadMoreCommand.NotifyCanExecuteChanged();
            if (homeLoadRequest is { } request && lease.UserId is not null && lease.IsCurrent)
            {
                privateDataLoadErrors.AddRange(await Home.LoadListeningDataAsync(request, lease));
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
        if (_api is null || _session.CurrentUser is null)
        {
            Home.ClearForViewerChange();
            using var anonymousLease = _session.Capture(cancellationToken);
            await Library.RefreshAsync(anonymousLease);
            NotifyAccountProperties();
            return;
        }

        await RunLoadingAsync(async token =>
        {
            using var lease = _session.Capture(token, requireSignedIn: true);
            _loadedAccountId = lease.UserId;
            var error = await Library.RefreshAsync(lease);
            if (error is not null) throw error;
        }, cancellationToken);
        NotifyAccountProperties();
    }

    public async Task SignInAsync(CancellationToken cancellationToken = default)
    {
        if (!_session.IsConfigured || _api is null) return;
        ClearError();
        await RunLoadingAsync(async token =>
        {
            Volatile.Write(ref _isSigningIn, true);
            try
            {
                await _session.SignInAsync(token);
                if (_session.CurrentUser is { } user)
                {
                    if (_loadedAccountId is not null && _loadedAccountId != user.Id) await ClearPrivateSessionAsync();
                    await InitializeAsync(token);
                }
            }
            finally { Volatile.Write(ref _isSigningIn, false); }
        }, cancellationToken);
        NotifyAccountProperties();
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        if (!_session.IsConfigured || _api is null) return;
        await RunLoadingAsync(async token =>
        {
            await FlushListenProgressAsync();
            if (_listenTracker is not null) await _listenTracker.ResetAsync();
            await _session.SignOutAsync(token);
            await RefreshUserDataAsync(token);
        }, cancellationToken);
        NotifyAccountProperties();
    }

    public async Task PlayCollectionAsync(CollectionViewModel collection)
    {
        if (_remoteQueue is not null && IsSignedIn && TryGetPlaybackContext(collection, out var context))
        {
            await StartRemotePlaybackAsync(context, new BeginningPlaybackStart());
            return;
        }
        await Library.OpenCollectionAsync(collection);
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

    private void UpdateSearchFollowState(string userId, bool isFollowing)
    {
        for (var index = 0; index < Search.Users.Count; index++)
            if (Search.Users[index].Id == userId)
                Search.Users[index] = Search.Users[index] with { IsFollowedByViewer = isFollowing };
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
        var source = new[] { Search.Tracks, ExploreTracks, Home.RecentTracks, Library.FavoriteTracks, Library.MyTracks }
            .Select(collection => collection.AsEnumerable())
            .Concat(Library.SelectedCollection is null ? [] : [Library.SelectedCollection.Tracks.AsEnumerable()])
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
        using var lease = _session.Capture(cancellationToken);
        _preparedPlaybackEntryId = null;
        var requestId = Interlocked.Increment(ref _playbackRequestId);
        var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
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
            lease.ThrowIfStale();
            if (requestId != Volatile.Read(ref _playbackRequestId)) return;
            var uri = BuildStreamUri(stream);
            _listenTracker?.Begin(stream.ListenId);
            await _playback.PlayAsync(uri, stream.PreviewDurationSeconds, requestCancellation.Token);
            lease.ThrowIfStale();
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

    private void OnLibraryPlaylistsChanged() => Home.SetHomePlaylists(Library.Playlists.Take(3));

    private TrackViewModel CreateQueueTrackViewModel(PlaybackQueueEntry entry, PlaybackTrack track) =>
        Library.CreateTrackViewModel(new Track(track.Id, track.Title, track.Artist, "Completed", track.DurationSeconds, 0,
            DateTime.UnixEpoch, DateTime.UnixEpoch, track.ArtistUserId ?? string.Empty, [], false), PlayTrackAsync, entry.Id,
            SelectRemoteQueueEntryAsync, () => CanControlPlayback);

    private void OnRemoteSnapshotChanged(PlaybackSnapshot snapshot)
    {
        var generation = _session.Generation;
        _uiDispatcher.Post(() =>
        {
            if (generation != _session.Generation || !IsSignedIn) return;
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
        var generation = _session.Generation;
        _uiDispatcher.Post(() =>
        {
            if (generation == _session.Generation) SetError(exception);
        });
    }

    private async Task CheckpointRemotePlaybackAsync(RemoteQueueClient remoteQueue, Guid entryId, MediaPlaybackState state)
    {
        var generation = _session.Generation;
        try { await remoteQueue.CheckpointAsync(entryId, state.PositionSeconds, state.IsPlaying); }
        catch (Exception exception)
        {
            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation) SetError(exception);
            });
        }
    }

    private void OnRemoteSessionReset()
    {
        Profile.InvalidatePendingRequests();
        Home.InvalidatePendingRequests();
        Search.InvalidateSessionRequests();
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
        var generation = _session.Generation;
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
            if (generation == _session.Generation) SetError(exception);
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

    private void OnSessionChanged(SessionChange change)
    {
        if (change.Generation != _session.Generation) return;
        Profile.InvalidatePendingRequests();
        Home.InvalidatePendingRequests();
        Search.InvalidateSessionRequests();
        if (change.IdentityChanged)
        {
            Search.ClearViewerState();
            _remotePollingCancellation?.Cancel();
            CancelCurrentPlayback();
            Interlocked.Increment(ref _playbackRequestId);
        }
        var signInFlow = Volatile.Read(ref _isSigningIn);
        _uiDispatcher.Post(() =>
        {
            if (change.Generation == _session.Generation) HandleSessionChanged(change, signInFlow);
        });
    }

    private void HandleSessionChanged(SessionChange change, bool signInFlow)
    {
        Profile.NotifySessionChanged();
        NotifyAccountProperties();
        if (signInFlow || !change.IdentityChanged) return;
        if (change.AccountId is null) _ = ClearPrivateSessionAsync();
        else if (_loadedAccountId != change.AccountId) _ = ResetForAccountChangeAsync();
        else if (_loadedAccountId is null) _ = InitializeAsync();
    }

    private async Task ResetForAccountChangeAsync()
    {
        await ClearPrivateSessionAsync();
        if (_session.CurrentUser is not null) await InitializeAsync();
    }

    private async Task ClearPrivateSessionAsync()
    {
        Profile.InvalidatePendingRequests();
        Home.InvalidatePendingRequests();
        _remotePollingCancellation?.Cancel();
        if (_listenTracker is not null) await _listenTracker.ResetAsync();
        CancelCurrentPlayback();
        _playback.Stop();
        Interlocked.Increment(ref _playbackRequestId);
        _loadedAccountId = null;
        IsShuffle = false;
        IsRepeat = false;
        CurrentTrack = null;
        _queue.Clear();
        Clear(Queue);
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        Search.ClearViewerState();
        Library.ApplyCurrentSnapshot();
        Home.ClearForViewerChange();
        Profile.ClearForViewerChange();
    }

    private async Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
    {
        var generation = _session.Generation;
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
            if (generation == _session.Generation) SetError(exception);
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
        Profile.InvalidatePendingRequests();
        Home.InvalidatePendingRequests();
        Interlocked.Increment(ref _playbackRequestId);
        CancelCurrentPlayback();
        _playback.StateChanged -= OnPlaybackStateChanged;
        _playback.Ended -= OnPlaybackEnded;
        _session.Changed -= OnSessionChanged;
        Library.PlaylistsChanged -= OnLibraryPlaylistsChanged;
        Library.Dispose();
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
        if (_session.CurrentUser is null || _session.AccountId != _loadedAccountId)
            throw new InvalidOperationException("Sign in to use this feature.");
    }

    private void NotifyAccountProperties()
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

    private async Task PlayFavoritesAsync()
    {
        if (_remoteQueue is not null && IsSignedIn)
            await StartRemotePlaybackAsync(new FavoritesPlaybackContext(), new BeginningPlaybackStart());
        else
            await PlayTracksAsync(Library.FavoriteTracks.ToArray());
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
    }

    private void SetError(Exception exception)
    {
        ErrorMessage = exception.Message;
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


