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
    private int _loadingCount;
    private string _errorMessage = string.Empty;
    private bool _isLoading;
    private bool _hasMoreSearchResults;
    private bool _isSigningIn;
    private string? _loadedAccountId;
    private Task? _disposeTask;
    private readonly object _disposeLock = new();

    public MusifyViewModel(MusifyApiClient? api, IMediaPlayback playback, SessionState session, LibraryStore libraryStore,
        TrackLibraryService trackLibrary, PlaylistLibraryService playlistLibrary, AlbumLibraryService albumLibrary,
        RemoteQueueClient? remoteQueue = null, IUiDispatcher? uiDispatcher = null, INavigationService? navigation = null)
    {
        _api = api;
        _session = session;
        _remoteQueue = remoteQueue;
        _uiDispatcher = uiDispatcher ?? new ImmediateUiDispatcher();
        _navigation = navigation ?? new NavigationService();
        Playback = new PlaybackCoordinator(_api, playback, _session, _remoteQueue, _uiDispatcher, RunLoadingAsync,
            SetError, ClearError, message => ErrorMessage = message, PlaybackSources, CreateQueueTrack, OnRemotePlaybackSessionReset);
        Playback.CommandsChanged += NotifyPlaybackCommands;
        Playback.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);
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
            Playback.PlayTracksAsync, Playback.StartRemotePlaybackAsync, _remoteQueue is not null, _session, SignInCommand, ExploreCommand);
        Library.PlaylistsChanged += OnLibraryPlaylistsChanged;
        OnLibraryPlaylistsChanged();
        PlayPauseCommand = new AsyncRelayCommand(() => Playback.TogglePlaybackAsync(), () => Playback.CurrentTrack is not null && Playback.CanControlPlayback);
        PreviousCommand = new AsyncRelayCommand(() => Playback.PlayPreviousAsync(), () => IsSignedIn && Playback.CanControlPlayback && Playback.CurrentQueue.Count > 0);
        NextCommand = new AsyncRelayCommand(() => Playback.PlayNextAsync(), () => IsSignedIn && Playback.CanControlPlayback && Playback.CurrentQueue.Count > 0);
        ToggleShuffleCommand = new AsyncRelayCommand(() => Playback.ToggleShuffleAsync(), () => IsSignedIn && Playback.CanControlPlayback);
        ToggleRepeatCommand = new AsyncRelayCommand(() => Playback.ToggleRepeatAsync(), () => IsSignedIn && Playback.CanControlPlayback);
        SeekCommand = new AsyncRelayCommand(() => SeekAsync(Playback.SeekPositionSeconds), () => Playback.CanSeek);
        TakeOverPlaybackCommand = new AsyncRelayCommand(() => Playback.TakeOverPlaybackAsync(), () => IsSignedIn && _remoteQueue is not null && Playback.IsPlayingOnAnotherDevice);
        RemoveQueueEntryCommand = new AsyncParameterCommand<TrackViewModel>(track => Playback.RemoveQueueEntryAsync(track), track => track.QueueEntryId is not null && Playback.CanControlPlayback);
        MoveQueueEntryCommand = new AsyncParameterCommand<QueueEntryMoveRequest>(request => Playback.MoveQueueEntryAsync(request), _ => Playback.CanControlPlayback);

        _session.Changed += OnSessionChanged;
        ExploreTracks.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasExploreTracks));
    }

    public PlaybackCoordinator Playback { get; }

    public LibraryViewModel Library { get; }
    public HomeViewModel Home { get; }
    public ObservableCollection<TrackViewModel> ExploreTracks { get; } = [];
    public ObservableCollection<TrackViewModel> Queue => Playback.Queue;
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
    public bool IsPlaybackOwnedByThisDevice => Playback.IsPlaybackOwnedByThisDevice;
    public bool IsPlayingOnAnotherDevice => Playback.IsPlayingOnAnotherDevice;
    public bool CanSeek => Playback.CanSeek;
    public bool CanSignIn => _session.IsConfigured;
    public string AccountName => _session.CurrentUser?.Name ?? (_session.IsConfigured ? "Not signed in" : "Sign in unavailable");
    public string PlaybackActionText => Playback.PlaybackActionText;
    public SearchViewModel Search { get; }
    public ProfileViewModel Profile { get; }
    public ObservableCollection<TrackViewModel> SearchResults => Search.Tracks;
    public bool IsPlaying => Playback.IsPlaying;
    public bool IsShuffle => Playback.IsShuffle;
    public bool IsRepeat => Playback.IsRepeat;
    public double Volume { get => Playback.Volume; set => Playback.Volume = value; }
    public double PositionSeconds => Playback.PositionSeconds;
    public double SeekPositionSeconds { get => Playback.SeekPositionSeconds; set => Playback.SeekPositionSeconds = value; }
    public double DurationSeconds => Playback.DurationSeconds;
    public string PositionText => Playback.PositionText;
    public string DurationText => Playback.DurationText;
    public TrackViewModel? CurrentTrack => Playback.CurrentTrack;
    public bool HasCurrentTrack => Playback.HasCurrentTrack;
    public IReadOnlyList<TrackViewModel> CurrentQueue => Playback.CurrentQueue;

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
                        Playback.ApplyRemoteSnapshot(snapshot);
                        Playback.StartRemotePolling(lease.Token);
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
            await Playback.FlushListenProgressAsync();
            await Playback.ResetListenTrackingAsync();
            await _session.SignOutAsync(token);
            await RefreshUserDataAsync(token);
        }, cancellationToken);
        NotifyAccountProperties();
    }

    public async Task PlayCollectionAsync(CollectionViewModel collection)
    {
        if (Playback.HasRemoteQueue && IsSignedIn && PlaybackCoordinator.TryGetPlaybackContext(collection, out var context))
        {
            await Playback.StartRemotePlaybackAsync(context, new BeginningPlaybackStart());
            return;
        }
        await Library.OpenCollectionAsync(collection);
        await Playback.PlayTracksAsync(collection.Tracks.ToList());
    }

    public void Seek(double positionSeconds) => _ = SeekAsync(positionSeconds);

    public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken = default) =>
        Playback.SeekAsync(positionSeconds, cancellationToken);

    public void SetVolume(double volume) => Volume = volume;

    public void Dispose()
    {
        _ = DisposeAsync();
    }

    public ValueTask DisposeAsync()
    {
        Task disposeTask;
        lock (_disposeLock)
            disposeTask = _disposeTask ??= DisposeCoreAsync();
        return new ValueTask(disposeTask);
    }

    private async Task DisposeCoreAsync()
    {
        Profile.InvalidatePendingRequests();
        Home.InvalidatePendingRequests();
        _session.Changed -= OnSessionChanged;
        Library.PlaylistsChanged -= OnLibraryPlaylistsChanged;
        Library.Dispose();
        await Playback.DisposeAsync();
    }

    private Task PlayTrackAsync(TrackViewModel track) => Playback.PlayTrackAsync(track);

    private IEnumerable<IEnumerable<TrackViewModel>> PlaybackSources()
    {
        yield return Search.Tracks;
        yield return ExploreTracks;
        yield return Home.RecentTracks;
        yield return Library.FavoriteTracks;
        yield return Library.MyTracks;
        if (Library.SelectedCollection is not null) yield return Library.SelectedCollection.Tracks;
    }

    private TrackViewModel CreateQueueTrack(PlaybackQueueEntry entry, PlaybackTrack track) =>
        Library.CreateTrackViewModel(new Track(track.Id, track.Title, track.Artist, "Completed", track.DurationSeconds, 0,
            DateTime.UnixEpoch, DateTime.UnixEpoch, track.ArtistUserId ?? string.Empty, [], false), PlayTrackAsync, entry.Id,
            Playback.SelectRemoteQueueEntryAsync, () => Playback.CanControlPlayback);

    private void OnRemotePlaybackSessionReset()
    {
        Profile.InvalidatePendingRequests();
        Home.InvalidatePendingRequests();
        Search.InvalidateSessionRequests();
    }

    private void NotifyPlaybackCommands()
    {
        SeekCommand.NotifyCanExecuteChanged();
        PlayPauseCommand.NotifyCanExecuteChanged();
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        ToggleShuffleCommand.NotifyCanExecuteChanged();
        ToggleRepeatCommand.NotifyCanExecuteChanged();
        TakeOverPlaybackCommand.NotifyCanExecuteChanged();
        RemoveQueueEntryCommand.NotifyCanExecuteChanged();
    }

    private void UpdateSearchFollowState(string userId, bool isFollowing)
    {
        for (var index = 0; index < Search.Users.Count; index++)
            if (Search.Users[index].Id == userId)
                Search.Users[index] = Search.Users[index] with { IsFollowedByViewer = isFollowing };
    }

    private void OnLibraryPlaylistsChanged() => Home.SetHomePlaylists(Library.Playlists.Take(3));

    private void OnSessionChanged(SessionChange change)
    {
        if (change.Generation != _session.Generation) return;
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
        await Playback.ResetPrivateStateAsync();
        _loadedAccountId = null;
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
        NotifyPlaybackCommands();
    }

    private async Task PlayFavoritesAsync()
    {
        if (Playback.HasRemoteQueue && IsSignedIn)
            await Playback.StartRemotePlaybackAsync(new FavoritesPlaybackContext(), new BeginningPlaybackStart());
        else
            await Playback.PlayTracksAsync(Library.FavoriteTracks.ToArray());
    }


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


