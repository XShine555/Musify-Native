using System.Runtime.ExceptionServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Profile
{
    public sealed class ViewedProfileViewModel : ObservableObject
    {
        const int HighlightedTrackCount = 4;

        const int HighlightsPageSize = 20;

        static readonly UserTrackFilters _publishedTracks =
            new UserTrackFilters(Search: null, Genre: null, TrackAudioStatus.Completed);

        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly INavigationService _navigation;

        readonly ITrackViewModelFactory _trackFactory;

        readonly ICollectionViewModelFactory _collectionFactory;

        readonly ILoadingScope _loading;

        readonly IErrorReporter _errors;

        readonly IFollowStateSink _followStates;

        readonly ArtistNameDirectory _artistNames;

        UserProfile? _profileUser;

        bool _isFollowingProfile;

        readonly LatestRequest _request;

        readonly LatestRequest _allTracksRequest;

        string? _allTracksUserId;

        int _loadingCount;

        public ViewedProfileViewModel(
            IMusifyApi api,
            SessionState session,
            INavigationService navigation,
            ITrackViewModelFactory trackFactory,
            ICollectionViewModelFactory collectionFactory,
            ILoadingScope loading,
            IErrorReporter errors,
            IFollowStateSink followStates,
            ArtistNameDirectory artistNames,
            TimeProvider time)
        {
            _api = api;
            _session = session;
            _navigation = navigation;
            _trackFactory = trackFactory;
            _collectionFactory = collectionFactory;
            _loading = loading;
            _errors = errors;
            _followStates = followStates;
            _artistNames = artistNames;
            _request = new LatestRequest(session, time);
            _allTracksRequest = new LatestRequest(session, time);
            loading.LoadingChanged += NotifyApplicationLoadingChanged;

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

                _artistNames.ShowProfile(value);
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

        public string RequestedUserId { get; private set; } = string.Empty;

        public BatchedObservableCollection<TrackViewModel> ProfileTracks { get; } = [];

        public BatchedObservableCollection<TrackViewModel> AllTracks { get; } = [];

        public PendingLoad AllTracksLoad { get; } = new PendingLoad();

        public BatchedObservableCollection<CollectionViewModel> ProfileAlbums { get; } = [];

        public BatchedObservableCollection<CollectionViewModel> ProfilePlaylists { get; } = [];

        public IAsyncRelayCommand ToggleFollowCommand { get; }

        public IAsyncRelayCommand<UserSummary> OpenUserProfileCommand { get; }

        public Task LoadUserProfileAsync(string userId, CancellationToken cancellationToken) =>
            string.IsNullOrWhiteSpace(userId)
                ? Task.CompletedTask
                : LoadUserProfileAsync(
                    userId,
                    () => _navigation.Navigate(new UserProfileTarget(userId), recordHistory: true),
                    cancellationToken);

        public Task RestoreUserProfileAsync(string userId, CancellationToken cancellationToken) =>
            LoadUserProfileAsync(
                userId,
                () =>
                {
                },
                cancellationToken);

        async Task LoadUserProfileAsync(string userId, Action onRequested, CancellationToken cancellationToken)
        {
            _errors.Clear();

            RequestedUserId = userId;
            using var pending = ContentLoad.Begin(hasContent: ProfileUser?.Id == userId);
            onRequested();

            await RunProfileOperationAsync(
                async loadingToken =>
                {
                    var result = await _request.RunAsync(
                        (_, token) => LoadProfileAsync(userId, token), TimeSpan.Zero, loadingToken);
                    if (result.Error != null)
                        ExceptionDispatchInfo.Throw(result.Error);
                },
                cancellationToken);
        }

        public async Task LoadAllTracksAsync(CancellationToken cancellationToken)
        {
            var userId = ProfileUser?.Id;
            if (userId == null || userId == _allTracksUserId)
                return;

            using var pending = AllTracksLoad.Begin(hasContent: false);
            var result = await _allTracksRequest.RunAsync(
                async (_, token) =>
                {
                    var tracks = await PageCollector.CollectAllAsync(
                        (pageNumber, pageSize, pageToken) => _api.Tracks.GetUserTracksAsync(
                            userId, pageNumber, pageSize, _publishedTracks, pageToken),
                        token);
                    token.ThrowIfCancellationRequested();

                    AllTracks.ReplaceAll(tracks
                        .Where(track => IsPublishedBy(track, userId))
                        .Select(_trackFactory.CreateTrack));
                    _allTracksUserId = userId;
                },
                TimeSpan.Zero,
                cancellationToken);

            if (result.Error != null)
                _errors.Report(result.Error);
        }

        public void InvalidatePendingRequests()
        {
            _request.Cancel();
            _allTracksRequest.Cancel();
        }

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
            ClearAllTracks();
            ProfileAlbums.Clear();
            ProfilePlaylists.Clear();
        }

        void ClearAllTracks()
        {
            _allTracksRequest.Cancel();
            _allTracksUserId = null;
            AllTracks.Clear();
        }

        static bool IsPublishedBy(Track track, string userId) =>
            track.OwnerUserId == userId && track.AudioStatus == TrackAudioStatus.Completed;

        async Task<IReadOnlyList<Track>> LoadHighlightedTracksAsync(string userId, CancellationToken cancellationToken)
        {
            var highlighted = new List<Track>();
            for (var pageNumber = 1; pageNumber <= PageCollector.MaximumPageCount; pageNumber++)
            {
                var page = await _api.Tracks.GetUserTracksAsync(
                    userId,
                    pageNumber,
                    HighlightsPageSize,
                    _publishedTracks,
                    cancellationToken);
                highlighted.AddRange(page.Items.Where(track => IsPublishedBy(track, userId)));
                if (highlighted.Count >= HighlightedTrackCount || !page.HasNextPage)
                    break;
            }

            return highlighted.Take(HighlightedTrackCount).ToArray();
        }

        void NotifyApplicationLoadingChanged() => ToggleFollowCommand.NotifyCanExecuteChanged();

        public void NotifySessionChanged()
        {
            OnPropertyChanged(nameof(IsOwnProfile));
            ToggleFollowCommand.NotifyCanExecuteChanged();
        }

        async Task LoadProfileAsync(string userId, CancellationToken cancellationToken)
        {
            try
            {
                var profileTask = _api.Users.GetUserProfileAsync(userId, cancellationToken);
                var tracksTask = LoadHighlightedTracksAsync(userId, cancellationToken);
                var albumsTask = PageCollector.CollectAllAsync(
                    (pageNumber, pageSize, token) => _api.Albums.GetUserAlbumsAsync(userId, pageNumber, pageSize, token),
                    cancellationToken);
                var summariesTask = LoadUserPlaylistSummariesAsync(userId, cancellationToken);

                await Task.WhenAll(profileTask, tracksTask, albumsTask, summariesTask);
                var profilePlaylists = await summariesTask;

                cancellationToken.ThrowIfCancellationRequested();

                var profile = await profileTask;
                ProfileUser = profile;
                IsFollowingProfile = profile.IsFollowing;

                ClearAllTracks();
                ProfileTracks.ReplaceAll((await tracksTask).Select(_trackFactory.CreateTrack));
                ProfileAlbums.ReplaceAll((await albumsTask).Select(_collectionFactory.CreateAlbum));
                ProfilePlaylists.ReplaceAll(profilePlaylists);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested && ProfileUser?.Id != userId)
            {
                ClearProfile();
                throw;
            }
        }

        async Task ToggleFollowAsync(CancellationToken cancellationToken)
        {
            var profile = ProfileUser;

            if (!CanToggleFollow() || profile == null)
                return;

            var following = !IsFollowingProfile;
            await RunProfileOperationAsync(async loadingToken =>
            {
                using var lease = _session.Capture(AuthRequirement.Required, loadingToken);
                if (following)
                    await _api.Users.FollowUserAsync(profile.Id, lease.Token);
                else
                    await _api.Users.UnfollowUserAsync(profile.Id, lease.Token);

                lease.ThrowIfStale();
                if (!ReferenceEquals(ProfileUser, profile))
                    return;

                IsFollowingProfile = following;
                ProfileUser = profile with
                {
                    IsFollowing = following,
                    FollowersCount = Math.Max(0, profile.FollowersCount + (following ? 1 : -1))
                };
                _followStates.ShowFollowState(profile.Id, following);
            }, cancellationToken);
        }

        bool CanToggleFollow() =>
            ProfileUser != null
            && ProfileUser.Id != _session.AccountId
            && _session.CurrentUser != null
            && !IsLoading
            && !_loading.IsLoading;

        async Task RunProfileOperationAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _loadingCount) == 1)
                OnPropertyChanged(nameof(IsLoading));

            ToggleFollowCommand.NotifyCanExecuteChanged();
            try
            {
                await _loading.RunAsync(operation, cancellationToken);
            }
            finally
            {
                if (Interlocked.Decrement(ref _loadingCount) == 0)
                    OnPropertyChanged(nameof(IsLoading));
                ToggleFollowCommand.NotifyCanExecuteChanged();
            }
        }

        async Task<IReadOnlyList<CollectionViewModel>> LoadUserPlaylistSummariesAsync(
            string userId, CancellationToken cancellationToken)
        {
            var playlists = await PageCollector.CollectAllAsync(
                (pageNumber, pageSize, token) => _api.Playlists.GetUserPlaylistsAsync(
                    userId,
                    pageNumber: pageNumber,
                    pageSize: pageSize,
                    cancellationToken: token,
                    onlyPublic: userId != _session.AccountId),
                cancellationToken);

            return await LoadPlaylistSummariesAsync(playlists, cancellationToken);
        }

        async Task<IReadOnlyList<CollectionViewModel>> LoadPlaylistSummariesAsync(
            IReadOnlyList<Playlist> playlists, CancellationToken cancellationToken)
        {
            var summaries = new List<CollectionViewModel>(playlists.Count);
            foreach (var batch in playlists.Chunk(4))
            {
                var results = await Task.WhenAll(batch.Select(async playlist =>
                {
                    if (playlist.TrackCount.HasValue && playlist.TrackCount.Value >= 0)
                        return _collectionFactory.CreatePlaylist(playlist, playlist.TrackCount.Value);

                    var tracks = await _api.Playlists.GetPlaylistTracksAsync(playlist.Id, 1, 1, cancellationToken);
                    if (tracks.TotalItemCount < 0)
                        throw new InvalidDataException("The Musify API returned an invalid playlist song count.");

                    return _collectionFactory.CreatePlaylist(playlist, tracks.TotalItemCount);
                }));
                summaries.AddRange(results);
            }

            return summaries;
        }
    }
}
