using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.ViewModels;

namespace Native.Core.Features.Profile;

public sealed class ProfileViewModel : ObservableObject
{
    private readonly MusifyApiClient? _api;
    private readonly IAuthenticationSession? _authentication;
    private readonly INavigationService _navigation;
    private readonly Func<Track, TrackViewModel> _createTrack;
    private readonly Func<Album, CollectionViewModel> _createAlbum;
    private readonly Func<Playlist, int, CollectionViewModel> _createPlaylist;
    private readonly Func<Func<CancellationToken, Task>, CancellationToken, Task> _runLoadingAsync;
    private readonly Action _clearError;
    private readonly Func<int> _getAccountGeneration;
    private readonly Func<string?> _getCurrentAccountId;
    private readonly Func<bool> _isApplicationLoading;
    private readonly Action<string, bool> _updateSearchFollowState;
    private UserProfile? _profileUser;
    private bool _isFollowingProfile;
    private int _requestId;
    private int _loadingCount;

    public ProfileViewModel(MusifyApiClient? api, IAuthenticationSession? authentication,
        INavigationService navigation, Func<Track, TrackViewModel> createTrack,
        Func<Album, CollectionViewModel> createAlbum, Func<Playlist, int, CollectionViewModel> createPlaylist,
        Func<Func<CancellationToken, Task>, CancellationToken, Task> runLoadingAsync, Action clearError,
        Func<int> getAccountGeneration, Func<string?> getCurrentAccountId,
        Func<bool> isApplicationLoading, Action<string, bool> updateSearchFollowState)
    {
        _api = api;
        _authentication = authentication;
        _navigation = navigation;
        _createTrack = createTrack;
        _createAlbum = createAlbum;
        _createPlaylist = createPlaylist;
        _runLoadingAsync = runLoadingAsync;
        _clearError = clearError;
        _getAccountGeneration = getAccountGeneration;
        _getCurrentAccountId = getCurrentAccountId;
        _isApplicationLoading = isApplicationLoading;
        _updateSearchFollowState = updateSearchFollowState;
        ToggleFollowCommand = new AsyncRelayCommand(ToggleFollowAsync, CanToggleFollow);
        OpenUserProfileCommand = new AsyncRelayCommand<UserSummary>(user =>
            user is null ? Task.CompletedTask : LoadUserProfileAsync(user.Id), user => user is not null);
    }

    public UserProfile? ProfileUser
    {
        get => _profileUser;
        private set
        {
            if (!SetProperty(ref _profileUser, value)) return;
            OnPropertyChanged(nameof(IsOwnProfile));
            ToggleFollowCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsOwnProfile => _authentication?.CurrentUser is { } user && ProfileUser?.Id == user.Id;
    public bool IsFollowingProfile
    {
        get => _isFollowingProfile;
        private set
        {
            if (SetProperty(ref _isFollowingProfile, value)) ToggleFollowCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsLoading => Volatile.Read(ref _loadingCount) > 0;
    public ObservableCollection<TrackViewModel> ProfileTracks { get; } = [];
    public ObservableCollection<CollectionViewModel> ProfileAlbums { get; } = [];
    public ObservableCollection<CollectionViewModel> ProfilePlaylists { get; } = [];
    public IAsyncRelayCommand ToggleFollowCommand { get; }
    public IAsyncRelayCommand<UserSummary> OpenUserProfileCommand { get; }

    public async Task LoadUserProfileAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (_api is null || string.IsNullOrWhiteSpace(userId)) return;
        var requestId = Interlocked.Increment(ref _requestId);
        var accountGeneration = _getAccountGeneration();
        _clearError();
        await RunProfileOperationAsync(token => LoadProfileAsync(userId, requestId, accountGeneration, token), cancellationToken);
    }

    public void InvalidatePendingRequests() => Interlocked.Increment(ref _requestId);

    public void ClearForViewerChange()
    {
        InvalidatePendingRequests();
        ProfileUser = null;
        IsFollowingProfile = false;
        ProfileTracks.Clear();
        ProfileAlbums.Clear();
        ProfilePlaylists.Clear();
    }

    public void NotifyApplicationLoadingChanged() => ToggleFollowCommand.NotifyCanExecuteChanged();

    private async Task LoadProfileAsync(string userId, int requestId, int accountGeneration, CancellationToken cancellationToken)
    {
        try
        {
            var profileTask = _api!.GetUserProfileAsync(userId, cancellationToken);
            var tracksTask = FetchAllPagesAsync(page => _api.GetUserTracksAsync(userId, page, 50, cancellationToken));
            var albumsTask = FetchAllPagesAsync(page => _api.GetUserAlbumsAsync(userId, page, 50, cancellationToken));
            var playlistsTask = FetchAllPagesAsync(page => _api.GetUserPlaylistsAsync(userId,
                onlyPublic: userId != _getCurrentAccountId(), pageNumber: page, pageSize: 50,
                cancellationToken: cancellationToken));
            await Task.WhenAll(profileTask, tracksTask, albumsTask, playlistsTask);
            var profilePlaylists = await LoadPlaylistSummariesAsync(await playlistsTask, cancellationToken);
            if (!IsCurrentRequest(requestId, accountGeneration)) return;

            var profile = await profileTask;
            ProfileUser = profile;
            IsFollowingProfile = profile.IsFollowing;
            Replace(ProfileTracks, (await tracksTask)
                .Where(track => track.OwnerUserId == userId && string.Equals(track.AudioStatus, "Completed", StringComparison.OrdinalIgnoreCase))
                .Select(_createTrack));
            Replace(ProfileAlbums, (await albumsTask).Select(_createAlbum));
            Replace(ProfilePlaylists, profilePlaylists);
            _navigation.Navigate(NativeRoute.UserProfile);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
    }

    private async Task ToggleFollowAsync()
    {
        if (_api is null || !CanToggleFollow() || ProfileUser is not { } profile) return;
        var accountGeneration = _getAccountGeneration();
        var requestId = Volatile.Read(ref _requestId);
        var following = !IsFollowingProfile;
        await RunProfileOperationAsync(async cancellationToken =>
        {
            if (following) await _api.FollowUserAsync(profile.Id, cancellationToken);
            else await _api.UnfollowUserAsync(profile.Id, cancellationToken);
            if (!IsCurrentRequest(requestId, accountGeneration) ||
                _authentication?.CurrentUser is null || ProfileUser?.Id != profile.Id) return;

            IsFollowingProfile = following;
            ProfileUser = profile with
            {
                IsFollowing = following,
                FollowersCount = Math.Max(0, profile.FollowersCount + (following ? 1 : -1))
            };
            _updateSearchFollowState(profile.Id, following);
        }, CancellationToken.None);
    }

    private bool CanToggleFollow() => ProfileUser is { } profile &&
        profile.Id != _getCurrentAccountId() && _authentication?.CurrentUser is not null &&
        !IsLoading && !_isApplicationLoading();

    private async Task RunProfileOperationAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _loadingCount) == 1) OnPropertyChanged(nameof(IsLoading));
        ToggleFollowCommand.NotifyCanExecuteChanged();
        try { await _runLoadingAsync(operation, cancellationToken); }
        finally
        {
            if (Interlocked.Decrement(ref _loadingCount) == 0) OnPropertyChanged(nameof(IsLoading));
            ToggleFollowCommand.NotifyCanExecuteChanged();
        }
    }

    private bool IsCurrentRequest(int requestId, int accountGeneration) =>
        requestId == Volatile.Read(ref _requestId) && accountGeneration == _getAccountGeneration();

    private async Task<IReadOnlyList<CollectionViewModel>> LoadPlaylistSummariesAsync(
        IReadOnlyList<Playlist> playlists, CancellationToken cancellationToken)
    {
        var summaries = new List<CollectionViewModel>(playlists.Count);
        foreach (var batch in playlists.Chunk(4))
        {
            var results = await Task.WhenAll(batch.Select(async playlist =>
            {
                var tracks = await _api!.GetPlaylistTracksAsync(playlist.Id, 1, 1, cancellationToken);
                if (tracks.TotalItemCount < 0)
                    throw new InvalidDataException("The Musify API returned an invalid playlist song count.");
                return _createPlaylist(playlist, tracks.TotalItemCount);
            }));
            summaries.AddRange(results);
        }
        return summaries;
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

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items) collection.Add(item);
    }
}
