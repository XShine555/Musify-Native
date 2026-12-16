using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Profile
{
    public sealed class ProfileViewModel : ObservableObject
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly INavigationService _navigation;

        readonly Func<Track, TrackViewModel> _createTrack;

        readonly Func<Album, CollectionViewModel> _createAlbum;

        readonly Func<Playlist, int, CollectionViewModel> _createPlaylist;

        readonly Func<Func<CancellationToken, Task>, CancellationToken, Task> _runLoadingAsync;

        readonly Action _clearError;

        readonly Func<bool> _isApplicationLoading;

        readonly Action<string, bool> _updateSearchFollowState;

        UserProfile? _profileUser;

        bool _isFollowingProfile;

        int _requestId;

        int _loadingCount;

        public ProfileViewModel(IMusifyApi api, SessionState session,
            INavigationService navigation, Func<Track, TrackViewModel> createTrack,
            Func<Album, CollectionViewModel> createAlbum, Func<Playlist, int, CollectionViewModel> createPlaylist,
            Func<Func<CancellationToken, Task>, CancellationToken, Task> runLoadingAsync, Action clearError,
            Func<bool> isApplicationLoading, Action<string, bool> updateSearchFollowState)
        {
            _api = api;
            _session = session;
            _navigation = navigation;
            _createTrack = createTrack;
            _createAlbum = createAlbum;
            _createPlaylist = createPlaylist;
            _runLoadingAsync = runLoadingAsync;
            _clearError = clearError;
            _isApplicationLoading = isApplicationLoading;
            _updateSearchFollowState = updateSearchFollowState;

            ToggleFollowCommand = new AsyncRelayCommand(ToggleFollowAsync, CanToggleFollow);
            OpenUserProfileCommand = new AsyncRelayCommand<UserSummary>(
                (user, cancellationToken) => user == null
                    ? Task.CompletedTask
                    : LoadUserProfileAsync(user.Id, cancellationToken),
                user => user != null);
        }

        public UserProfile? ProfileUser
        {
            get => _profileUser;
            private set
            {
                if (!SetProperty(ref _profileUser, value))
                    return;

                OnPropertyChanged(nameof(IsOwnProfile));
                ToggleFollowCommand.NotifyCanExecuteChanged();
            }
        }

        public bool IsOwnProfile => _session.CurrentUser != null && ProfileUser?.Id == _session.CurrentUser.Id;

        public bool IsFollowingProfile
        {
            get => _isFollowingProfile;
            private set
            {
                if (SetProperty(ref _isFollowingProfile, value))
                    ToggleFollowCommand.NotifyCanExecuteChanged();
            }
        }

        public bool IsLoading => Volatile.Read(ref _loadingCount) > 0;

        public PendingLoad ContentLoad { get; } = new PendingLoad();

        // The account the profile page was last opened for.
        public string RequestedUserId { get; private set; } = string.Empty;

        public BatchedObservableCollection<TrackViewModel> ProfileTracks { get; } = [];

        public BatchedObservableCollection<CollectionViewModel> ProfileAlbums { get; } = [];

        public BatchedObservableCollection<CollectionViewModel> ProfilePlaylists { get; } = [];

        public IAsyncRelayCommand ToggleFollowCommand { get; }

        public IAsyncRelayCommand<UserSummary> OpenUserProfileCommand { get; }

        public async Task LoadUserProfileAsync(string userId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return;

            var requestId = Interlocked.Increment(ref _requestId);
            _clearError();

            // The page opens before its data arrives, so it can draw its own loading shapes.
            RequestedUserId = userId;
            using var pending = ContentLoad.Begin(hasContent: ProfileUser?.Id == userId);
            _navigation.Navigate(NativeRoute.UserProfile, recordHistory: true);

            await RunProfileOperationAsync(
                lease => LoadProfileAsync(userId, requestId, lease),
                requireSignedIn: false,
                cancellationToken);
        }

        public void InvalidatePendingRequests() => Interlocked.Increment(ref _requestId);

        public void ClearForViewerChange()
        {
            InvalidatePendingRequests();
            ClearProfile();
        }

        void ClearProfile()
        {
            ProfileUser = null;
            IsFollowingProfile = false;
            ProfileTracks.Clear();
            ProfileAlbums.Clear();
            ProfilePlaylists.Clear();
        }

        public void NotifyApplicationLoadingChanged() => ToggleFollowCommand.NotifyCanExecuteChanged();

        public void NotifySessionChanged()
        {
            OnPropertyChanged(nameof(IsOwnProfile));
            ToggleFollowCommand.NotifyCanExecuteChanged();
        }

        async Task LoadProfileAsync(string userId, int requestId, SessionLease lease)
        {
            try
            {
                var cancellationToken = lease.Token;
                var profileTask = _api.Users.GetUserProfileAsync(userId, cancellationToken);
                var tracksTask = FetchAllPagesAsync(
                    page => _api.Tracks.GetUserTracksAsync(userId, page, 50, cancellationToken));
                var albumsTask = FetchAllPagesAsync(
                    page => _api.Albums.GetUserAlbumsAsync(userId, page, 50, cancellationToken));
                var playlistsTask = FetchAllPagesAsync(page => _api.Playlists.GetUserPlaylistsAsync(userId,
                    onlyPublic: userId != _session.AccountId, pageNumber: page, pageSize: 50,
                    cancellationToken: cancellationToken));

                await Task.WhenAll(profileTask, tracksTask, albumsTask, playlistsTask);
                var profilePlaylists = await LoadPlaylistSummariesAsync(await playlistsTask, cancellationToken);

                if (!IsCurrentRequest(requestId, lease))
                    return;

                var profile = await profileTask;
                ProfileUser = profile;
                IsFollowingProfile = profile.IsFollowing;

                ProfileTracks.ReplaceAll((await tracksTask)
                    .Where(track =>
                        track.OwnerUserId == userId
                        && track.AudioStatus == TrackAudioStatus.Completed)
                    .Select(_createTrack));
                ProfileAlbums.ReplaceAll((await albumsTask).Select(_createAlbum));
                ProfilePlaylists.ReplaceAll(profilePlaylists);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception) when (IsCurrentRequest(requestId, lease) && ProfileUser?.Id != userId)
            {
                // The page already shows this request, so another account's profile must not stay on it.
                ClearProfile();
                throw;
            }
        }

        async Task ToggleFollowAsync(CancellationToken cancellationToken)
        {
            var profile = ProfileUser;

            if (!CanToggleFollow() || profile == null)
                return;

            var requestId = Volatile.Read(ref _requestId);
            var following = !IsFollowingProfile;
            await RunProfileOperationAsync(async lease =>
            {
                if (following)
                    await _api.Users.FollowUserAsync(profile.Id, lease.Token);
                else
                    await _api.Users.UnfollowUserAsync(profile.Id, lease.Token);

                if (!IsCurrentRequest(requestId, lease)
                    || _session.CurrentUser == null
                    || ProfileUser?.Id != profile.Id)
                    return;

                IsFollowingProfile = following;
                ProfileUser = profile with
                {
                    IsFollowing = following,
                    FollowersCount = Math.Max(0, profile.FollowersCount + (following ? 1 : -1))
                };
                _updateSearchFollowState(profile.Id, following);
            }, requireSignedIn: true, cancellationToken);
        }

        bool CanToggleFollow() =>
            ProfileUser != null
            && ProfileUser.Id != _session.AccountId
            && _session.CurrentUser != null
            && !IsLoading
            && !_isApplicationLoading();

        async Task RunProfileOperationAsync(Func<SessionLease, Task> operation, bool requireSignedIn,
            CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _loadingCount) == 1)
                OnPropertyChanged(nameof(IsLoading));

            ToggleFollowCommand.NotifyCanExecuteChanged();
            try
            {
                await _runLoadingAsync(async loadingToken =>
                {
                    using var lease = _session.Capture(requireSignedIn, loadingToken);
                    await operation(lease);
                }, cancellationToken);
            }
            finally
            {
                if (Interlocked.Decrement(ref _loadingCount) == 0)
                    OnPropertyChanged(nameof(IsLoading));
                ToggleFollowCommand.NotifyCanExecuteChanged();
            }
        }

        bool IsCurrentRequest(int requestId, SessionLease lease) =>
            requestId == Volatile.Read(ref _requestId) && lease.IsCurrent;

        async Task<IReadOnlyList<CollectionViewModel>> LoadPlaylistSummariesAsync(
            IReadOnlyList<Playlist> playlists, CancellationToken cancellationToken)
        {
            var summaries = new List<CollectionViewModel>(playlists.Count);
            foreach (var batch in playlists.Chunk(4))
            {
                var results = await Task.WhenAll(batch.Select(async playlist =>
                {
                    if (playlist.TrackCount.HasValue && playlist.TrackCount.Value >= 0)
                        return _createPlaylist(playlist, playlist.TrackCount.Value);

                    var tracks = await _api.Playlists.GetPlaylistTracksAsync(playlist.Id, 1, 1, cancellationToken);
                    if (tracks.TotalItemCount < 0)
                        throw new InvalidDataException("The Musify API returned an invalid playlist song count.");

                    return _createPlaylist(playlist, tracks.TotalItemCount);
                }));
                summaries.AddRange(results);
            }

            return summaries;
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
                    throw new InvalidDataException(
                        "The Musify API returned an empty page that claims to have more results.");

                items.AddRange(page.Items);

                if (!page.HasNextPage)
                    return items;

                pageNumber++;
            }

            throw new InvalidDataException("The Musify API returned more than 1000 pages.");
        }

    }
}
