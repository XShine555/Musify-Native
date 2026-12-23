using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class LibraryViewModel : ObservableObject, IDisposable, ITrackActions, ICollectionActions,
        ITrackViewModelFactory, ICollectionViewModelFactory, ILibraryEditorHost
    {
        static readonly CompositeFormat _tracksNotAdded = CompositeFormat.Parse(UiText.AlbumTracksNotAddedFormat);

        static readonly CompositeFormat _tracksNotAddedRefreshFailed =
            CompositeFormat.Parse(UiText.AlbumTracksNotAddedRefreshFailedFormat);

        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly LibraryStore _store;

        readonly TrackLibraryService _tracks;

        readonly PlaylistLibraryService _playlists;

        readonly AlbumLibraryService _albums;

        readonly IUiDispatcher _dispatcher;

        readonly TimeProvider _time;

        readonly INavigationService _navigation;

        readonly ILibraryPlayBack _playBack;

        readonly IErrorReporter _errors;

        readonly ILoadingScope _loading;

        readonly ITrackLikes _likes;

        readonly PlayBackSources _sources;

        readonly LibraryProjection _projection;

        readonly TrackRowRegistry _rows;

        readonly List<IPartialTrackList> _partialLists = [];

        int _trackPlayRequest;

        LibrarySnapshot _snapshot;

        CollectionViewModel? _selectedCollection;

        TaskCompletionSource? _partialCollectionLoad;

        string _albumActionMessage = string.Empty;

        bool _disposed;

        public LibraryViewModel(
            IMusifyApi api,
            SessionState session,
            LibraryStore store,
            TrackLibraryService tracks,
            PlaylistLibraryService playlists,
            AlbumLibraryService albums,
            IUiDispatcher dispatcher,
            INavigationService navigation,
            ILibraryPlayBack playBack,
            IErrorReporter errors,
            ILoadingScope loading,
            IArtistNames artistNames,
            TrackRowRegistry rows,
            ITrackLikes likes,
            PlayBackSources sources,
            TimeProvider time)
        {
            _api = api;
            _session = session;
            _store = store;
            _tracks = tracks;
            _playlists = playlists;
            _albums = albums;
            _dispatcher = dispatcher;
            _time = time;
            _navigation = navigation;
            _playBack = playBack;
            _errors = errors;
            _loading = loading;
            _likes = likes;
            _rows = rows;
            _sources = sources;
            _snapshot = store.Snapshot;
            _projection = new LibraryProjection(api, this, this, artistNames, rows);

            var playlistEditor = new PlaylistEditorViewModel(this, new CoAuthorEditorViewModel(api, session, time, errors));
            var albumEditor = new AlbumEditorViewModel(this);
            var trackEditor = new TrackEditorViewModel(
                this,
                navigation,
                new CoAuthorEditorViewModel(api, session, time, errors));
            Editor = new LibraryEditorViewModel(navigation, this, session, playlistEditor, albumEditor, trackEditor);

            sources.Register(FavoriteTracks);
            sources.Register(MyTracks);
            PlayFavoritesCommand = new AsyncRelayCommand(PlayFavoritesAsync, () => HasFavoriteTracks);
            DeleteTrackCommand = new AsyncRelayCommand<TrackViewModel>(
                (item, cancellationToken) => item == null
                    ? Task.CompletedTask
                    : DeleteTrackAsync(item.Id, cancellationToken),
                item => item != null && MyTracks.Contains(item));
            AddTrackToSelectedPlaylistCommand = new AsyncRelayCommand<TrackViewModel>(
                (item, cancellationToken) => SelectedCollection?.Playlist != null && item != null
                    ? AddTrackToPlaylistAsync(SelectedCollection.Playlist.Id, item.Id, cancellationToken)
                    : Task.CompletedTask,
                _ => CanManageSelectedCollection);
            RemoveTrackFromSelectedPlaylistCommand = new AsyncRelayCommand<TrackViewModel>(
                (item, cancellationToken) => SelectedCollection?.Playlist != null && item != null
                    ? RemoveTrackFromPlaylistAsync(SelectedCollection.Playlist.Id, item.Id, cancellationToken)
                    : Task.CompletedTask,
                _ => CanManageSelectedCollection);

            ContentLoad.PropertyChanged += (_, _) => NotifyEmptyStates();
            store.SnapshotChanged += OnSnapshotChanged;
            errors.ErrorChanged += NotifyErrorChanged;
            loading.LoadingChanged += NotifyApplicationLoadingChanged;
            ApplySnapshot(_snapshot);
        }

        public event Action? PlaylistsChanged;

        public event Action? FavoritesChanged;

        public event Action<CollectionViewModel>? CollectionTracksChanged;

        internal event Action? OwnedTracksChanged;

        internal event Action<Track>? TrackChanged;

        public LibraryEditorViewModel Editor { get; }

        public PendingLoad ContentLoad { get; } = new PendingLoad();

        public ObservableCollection<TrackViewModel> FavoriteTracks { get; } = [];

        public ObservableCollection<TrackViewModel> MyTracks { get; } = [];

        public ObservableCollection<CollectionViewModel> Collections { get; } = [];

        public ObservableCollection<CollectionViewModel> Playlists { get; } = [];

        public ObservableCollection<CollectionViewModel> Albums { get; } = [];

        public BatchedObservableCollection<AvailableGenre> AvailableGenres { get; } = [];

        public int FavoriteTrackCount => FavoriteTracks.Count;

        public string FavoriteDurationText => DurationFormatter.MinutesAndSeconds(SumDurationSeconds(FavoriteTracks));

        public string FavoritesMetadataText => FormatFavoritesMetadata(FavoriteTracks);

        public bool HasFavoriteTracks => FavoriteTracks.Count > 0;

        public bool HasPlaylists => Playlists.Count > 0;

        public bool HasAlbums => Albums.Count > 0;

        public bool ShowsEmptyFavorites => !HasFavoriteTracks && !ContentLoad.IsPending;

        public bool ShowsEmptyPlaylists => !HasPlaylists && !ContentLoad.IsPending;

        public bool IsContentLoaded => _store.Snapshot.IsLoaded;

        public string? CurrentAccountId => _session.AccountId;

        public string AccountName => _session.AccountName;

        public bool IsLoading => _loading.IsLoading;

        public string ErrorMessage => _errors.ErrorMessage;

        public bool HasError => _errors.HasError;

        public bool IsAlbumCreationBlocked => _albums.IsCreationBlocked;

        public string AlbumActionMessage
        {
            get => _albumActionMessage;
            private set => SetProperty(ref _albumActionMessage, value);
        }

        public CollectionViewModel? SelectedCollection
        {
            get => _selectedCollection;
            private set
            {
                if (!SetProperty(ref _selectedCollection, value))
                    return;

                _sources.ShowCollection(value?.Tracks);
                NotifyPlaylistPermissionsChanged();
            }
        }

        public bool CanManageSelectedCollection => CanEditPlaylist(SelectedCollection?.Playlist);

        public bool CanDeleteSelectedPlaylist => CanEditPlaylist(SelectedCollection?.Playlist)
            && SelectedCollection?.Playlist?.Role != ResourceRole.CoAuthor;

        public bool CanLeaveSelectedPlaylist => CanEditPlaylist(SelectedCollection?.Playlist)
            && SelectedCollection?.Playlist?.Role == ResourceRole.CoAuthor;

        public bool CanSelectQueueEntry => _playBack.CanControlPlayBack;

        public bool ShowsPlaylistLinks => _session.CurrentUser != null && HasPlaylists;

        public AsyncRelayCommand<TrackViewModel> DeleteTrackCommand { get; }

        public AsyncRelayCommand<TrackViewModel> AddTrackToSelectedPlaylistCommand { get; }

        public AsyncRelayCommand<TrackViewModel> RemoveTrackFromSelectedPlaylistCommand { get; }

        public AsyncRelayCommand PlayFavoritesCommand { get; }

        public TrackViewModel CreateTrack(Track track) =>
            _projection.CreateTrack(_snapshot, track, queueEntryId: null);

        public CollectionViewModel CreateAlbum(Album album) => _projection.CreateAlbum(album);

        public CollectionViewModel CreatePlaylist(Playlist playlist, int? count) =>
            _projection.CreatePlaylist(playlist, count);

        public async Task PlayAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            var request = Interlocked.Increment(ref _trackPlayRequest);
            var generation = _session.Generation;

            var partialLoad = _partialCollectionLoad;
            var collection = SelectedCollection;
            if (partialLoad != null && collection != null && collection.Tracks.Contains(track))
            {
                await partialLoad.Task.WaitAsync(cancellationToken);
                if (request != Volatile.Read(ref _trackPlayRequest) || generation != _session.Generation)
                    return;

                track = collection.Tracks.FirstOrDefault(item => item.Id == track.Id) ?? track;
            }

            if (track.CanPlay && ShouldQueueAllOwnedTracks(track))
            {
                await LoadAllOwnedTracksAsync(cancellationToken);
                if (request != Volatile.Read(ref _trackPlayRequest) || generation != _session.Generation)
                    return;

                track = MyTracks.FirstOrDefault(item => item.Id == track.Id) ?? track;
            }

            await _playBack.PlayTrackAsync(track, cancellationToken);
        }

        public async Task PlayAsync(CollectionViewModel collection, CancellationToken cancellationToken)
        {
            if (_playBack.UsesRemoteQueue && PlayBackCoordinator.TryGetPlayBackContext(collection, out var context))
            {
                await _playBack.StartRemotePlayBackAsync(context, new BeginningPlayBackStart(), cancellationToken);
                return;
            }

            await OpenAsync(collection, cancellationToken);
            await _playBack.PlayTracksAsync(collection.Tracks.ToList(), cancellationToken);
        }

        public async Task PlayFavoritesAsync(CancellationToken cancellationToken)
        {
            if (_playBack.UsesRemoteQueue)
            {
                await _playBack.StartRemotePlayBackAsync(
                    new FavoritesPlayBackContext(),
                    new BeginningPlayBackStart(),
                    cancellationToken);
                return;
            }

            await _playBack.PlayTracksAsync(FavoriteTracks.ToArray(), cancellationToken);
        }

        public Task SelectQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            _playBack.SelectRemoteQueueEntryAsync(queueEntryId, cancellationToken);

        public Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            _likes.ToggleAsync(track, cancellationToken);

        public void RecordFailure(Exception exception, string operation) => _errors.Record(exception, operation);

        public void RegisterPartialList(IPartialTrackList list) => _partialLists.Add(list);

        public void SelectCollection(CollectionViewModel? collection) => SelectedCollection = collection;

        public void ResetAlbumCreation()
        {
            _albums.ResetCreationBlock();
            OnPropertyChanged(nameof(IsAlbumCreationBlocked));
        }

        bool ShouldQueueAllOwnedTracks(TrackViewModel track) =>
            _session.CurrentUser != null
            && !_playBack.HasRemoteQueue
            && _partialLists.Any(list => list.IsPartial && list.Contains(track));

        public bool CanEditPlaylist(CollectionViewModel collection) => CanEditPlaylist(collection.Playlist);

        public bool IsLiked(Guid trackId) => _snapshot.IsLiked(trackId);

        public SessionLease CaptureWriteLease(CancellationToken cancellationToken) =>
            _session.Capture(AuthRequirement.Required, cancellationToken);

        public void ApplyCurrentSnapshot() => ApplySnapshot(_store.Snapshot);

        void NotifyApplicationLoadingChanged()
        {
            OnPropertyChanged(nameof(IsLoading));
            Editor.NotifyApplicationLoadingChanged();
        }

        void NotifyErrorChanged()
        {
            OnPropertyChanged(nameof(ErrorMessage));
            OnPropertyChanged(nameof(HasError));
        }

        public void NotifySessionChanged()
        {
            OnPropertyChanged(nameof(CurrentAccountId));
            OnPropertyChanged(nameof(AccountName));
            OnPropertyChanged(nameof(ShowsPlaylistLinks));
            NotifyPlaylistPermissionsChanged();
        }

        public async Task LoadAvailableGenresAsync(CancellationToken cancellationToken)
        {
            if (AvailableGenres.Count > 0)
                return;

            await _loading.RunAsync(async token =>
            {
                using var lease = _session.Capture(AuthRequirement.Optional, token);
                var genres = await _api.Tracks.GetAvailableGenresAsync(lease.Token);
                lease.ThrowIfStale();
                AvailableGenres.ReplaceAll(genres);
            }, cancellationToken);
        }

        public async Task<Exception?> RefreshAsync(SessionLease lease)
        {
            using var pending = ContentLoad.Begin(hasContent: IsContentLoaded);
            var error = await _store.RefreshAsync(lease);
            lease.ThrowIfStale();
            ApplySnapshot(_store.Snapshot);

            return error;
        }

        public Task OpenAsync(CollectionViewModel collection, CancellationToken cancellationToken) =>
            _loading.RunAsync(async token =>
            {
                using var lease = _session.Capture(AuthRequirement.Optional, token);
                await OpenCollectionAsync(collection, lease);
            }, cancellationToken);

        public Task CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken cancellationToken) =>
            RunPlaylistCreationAsync(lease => _playlists.CreateAsync(lease, request), cancellationToken);

        public Task CreatePlaylistWithCoverAsync(
            string name,
            string? description,
            PlaylistVisibility visibility,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunPlaylistCreationAsync(
                lease => _playlists.CreateWithCoverAsync(lease, name, description, visibility, picture, content),
                cancellationToken);

        public Task ChangePlaylistAsync(
            Guid id,
            ChangePlaylistRequest request,
            CancellationToken cancellationToken) =>
            RunPlaylistChangeAsync(id, lease => _playlists.ChangeAsync(lease, id, request), cancellationToken);

        public Task ChangePlaylistWithCoverAsync(
            Guid id,
            ChangePlaylistRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunPlaylistChangeAsync(
                id,
                lease => _playlists.ChangeWithCoverAsync(lease, id, request, picture, content),
                cancellationToken);

        public async Task DeletePlaylistAsync(Guid id, CancellationToken cancellationToken)
        {
            using var lease = CaptureWriteLease(cancellationToken);
            await DeletePlaylistAsync(id, lease);
        }

        public Task DeletePlaylistAsync(Guid id, SessionLease lease) => RunWriteWithLeaseAsync(async _ =>
        {
            if (!HasPlaylist(lease, id)
                || _store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role == ResourceRole.CoAuthor))
                return;

            lease.ThrowIfStale();
            await _playlists.DeleteAsync(lease, id);
            lease.ThrowIfStale();

            SelectedCollection = null;
            _navigation.Navigate(NativeRoute.Library, recordHistory: true);
        }, lease, lease.Token);

        public Task AddTrackToPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await _playlists.AddTrackAsync(lease, playlistId, trackId);
            await OpenCollectionAsync(Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId), lease);
        }, cancellationToken);

        public Task RemoveTrackFromPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await _playlists.RemoveTrackAsync(lease, playlistId, trackId);
            await OpenCollectionAsync(Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId), lease);
        }, cancellationToken);

        public Task AddAlbumToPlaylistAsync(
            Guid albumId,
            Guid playlistId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            AlbumActionMessage = string.Empty;

            var album = Albums.FirstOrDefault(p => p.Album?.Id == albumId)?.Album
                ?? throw new UserMessageException(UiText.AlbumNoLongerInLibrary);
            var playlist = Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId)?.Playlist
                ?? throw new UserMessageException(UiText.PlaylistNoLongerInLibrary);

            var count = await _playlists.AddAlbumAsync(lease, playlistId, albumId);
            AlbumActionMessage = UiTextFormatter.Format(
                count == 0 ? UiText.AlbumAlreadyInPlaylistFormat : UiText.AlbumAddedToPlaylistFormat,
                album.Title,
                playlist.Name);
        }, cancellationToken);

        public Task UploadTrackAsync(TrackUploadRequest request, CancellationToken cancellationToken) =>
            RunWriteAsync(lease => _tracks.UploadAsync(lease, request), cancellationToken);

        public Task ChangeTrackAsync(Guid id, ChangeTrackRequest request, CancellationToken cancellationToken) =>
            RunTrackChangeAsync(lease => _tracks.ChangeAsync(lease, id, request), cancellationToken);

        public Task ChangeTrackWithCoverAsync(
            Guid id,
            ChangeTrackRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunTrackChangeAsync(
                lease => _tracks.ChangeWithCoverAsync(lease, id, request, picture, content),
                cancellationToken);

        public Task DeleteTrackAsync(Guid id, CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (HasOwnedTrack(lease, id))
                await _tracks.DeleteAsync(lease, id);
        }, cancellationToken);

        public Task LoadAllOwnedTracksAsync(CancellationToken cancellationToken) =>
            _loading.RunAsync(async token =>
            {
                using var lease = _session.Capture(AuthRequirement.Required, token);
                await _store.LoadAllOwnedTracksAsync(lease);
            }, cancellationToken);

        public Task CreateAlbumWithCoverAsync(
            string title,
            string? description,
            int? year,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            var trackIds = MyTracks
                .Where(track => track.IsAlbumTrackSelected)
                .Select(track => track.Id)
                .ToArray();
            var result = await _albums.CreateWithCoverAsync(lease, title, description, year, picture, content, trackIds);
            OnPropertyChanged(nameof(IsAlbumCreationBlocked));
            if (result.OutcomeUnknown)
            {
                _errors.Report(result.Error ?? new UserMessageException(UiText.AlbumCreationUnconfirmed));
                return;
            }

            Editor.Album.ClearSongSelection();

            if (result.Error != null)
            {
                var collection = result.Album == null
                    ? null
                    : Albums.FirstOrDefault(item => item.Album?.Id == result.Album.Id);
                if (collection == null)
                    _navigation.Navigate(NativeRoute.Albums, recordHistory: true);
                else
                    await OpenCollectionAsync(collection, lease);

                var message = result.RefreshError == null
                    ? string.Format(
                        CultureInfo.CurrentCulture,
                        _tracksNotAdded,
                        UserFacingError.Describe(result.Error))
                    : string.Format(
                        CultureInfo.CurrentCulture,
                        _tracksNotAddedRefreshFailed,
                        UserFacingError.Describe(result.RefreshError));
                _errors.Report(new UserMessageException(message, result.Error));
                return;
            }

            Editor.FinishAlbumCreation();
            _navigation.Navigate(NativeRoute.Albums, recordHistory: true);
            if (result.RefreshError != null)
                _errors.Report(result.RefreshError);
        }, cancellationToken);

        public Task ChangeAlbumAsync(
            Guid id,
            ChangeAlbumRequest request,
            CancellationToken cancellationToken) =>
            RunAlbumChangeAsync(id, lease => _albums.ChangeAsync(lease, id, request), cancellationToken);

        public Task ChangeAlbumWithCoverAsync(
            Guid id,
            ChangeAlbumRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunAlbumChangeAsync(
                id,
                lease => _albums.ChangeWithCoverAsync(lease, id, request, picture, content),
                cancellationToken);

        public Task DeleteAlbumAsync(Guid id, CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (HasAlbum(lease, id))
                await _albums.DeleteAsync(lease, id);
        }, cancellationToken);

        public Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken) =>
            RunWriteAsync(
                lease => _albums.AddTrackAsync(lease, albumId, trackId),
                cancellationToken);

        public Task RemoveTrackFromAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken) =>
            RunWriteAsync(
                lease => _albums.RemoveTrackAsync(lease, albumId, trackId),
                cancellationToken);

        public SearchDebouncer CreateSearchDebouncer(Action refresh) => new SearchDebouncer(_time, _dispatcher, refresh);

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _store.SnapshotChanged -= OnSnapshotChanged;
            _errors.ErrorChanged -= NotifyErrorChanged;
            _loading.LoadingChanged -= NotifyApplicationLoadingChanged;
        }

        internal bool CanEditPlaylist(Playlist? playlist) =>
            _session.CurrentUser != null
            && playlist != null
            && Playlists.Any(item => item.Playlist?.Id == playlist.Id && item.Playlist.Role != ResourceRole.None);

        internal Task LeavePlaylistAsync(Guid id, CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            var userId = lease.UserId;
            if (userId == null || !HasPlaylist(lease, id)
                || !_store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role == ResourceRole.CoAuthor))
                return;

            await _api.CoAuthors.RemoveAsync(CoAuthorResource.Playlist, id, userId, lease.Token);
            lease.ThrowIfStale();
            var refresh = await _store.RefreshPlaylistsAsync(lease);
            lease.ThrowIfStale();
            SelectedCollection = null;
            ApplySnapshot(_store.Snapshot);
            _navigation.Navigate(NativeRoute.Library, recordHistory: true);
            if (refresh.Error != null)
                _errors.Report(refresh.Error);
        }, cancellationToken);

        internal Task DeleteMusicTrackAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                if (track.Track.OwnerUserId == lease.UserId)
                    await _tracks.DeleteAsync(lease, track.Id);
            }, cancellationToken);

        static double SumDurationSeconds(IEnumerable<TrackViewModel> tracks) =>
            tracks.Sum(track => Math.Max(0, track.Track.Duration));

        static string FormatFavoritesMetadata(IReadOnlyCollection<TrackViewModel> tracks)
        {
            var songs = UiTextFormatter.Count(tracks.Count, UiText.SongCountSingularFormat, UiText.SongCountFormat);
            if (tracks.Count == 0)
                return songs;

            var duration = DurationFormatter.MinutesAndSecondsWithoutPadding(SumDurationSeconds(tracks));

            return UiTextFormatter.Format(UiText.MetadataTripleFormat, songs, duration, UiText.Public);
        }

        Task RunPlaylistCreationAsync(
            Func<SessionLease, Task<PlaylistWriteResult>> create,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            var result = await create(lease);
            Editor.FinishPlaylistEdit();
            if (result.RefreshError != null)
                _errors.Report(result.RefreshError);
        }, cancellationToken);

        Task RunPlaylistChangeAsync(
            Guid id,
            Func<SessionLease, Task<PlaylistWriteResult>> change,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, id))
                return;

            var result = await change(lease);
            ApplySnapshot(_store.Snapshot);
            var item = Playlists.FirstOrDefault(p => p.Playlist?.Id == id);
            if (item == null)
            {
                _store.UpsertPlaylistUnderLease(lease, result.Playlist);
                ApplySnapshot(_store.Snapshot);
                item = Playlists.First(p => p.Playlist?.Id == id);
            }

            await OpenCollectionAsync(item, lease);
            if (result.RefreshError != null)
                _errors.Report(result.RefreshError);
        }, cancellationToken);

        Task RunTrackChangeAsync(Func<SessionLease, Task<Track>> change, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                var track = await change(lease);
                TrackChanged?.Invoke(track);
            }, cancellationToken);

        Task RunAlbumChangeAsync(Guid id, Func<SessionLease, Task> change, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                if (HasAlbum(lease, id))
                    await change(lease);
            }, cancellationToken);

        Task RunWriteAsync(Func<SessionLease, Task> action, CancellationToken cancellationToken) =>
            _loading.RunAsync(async loadingToken =>
            {
                using var lease = _session.Capture(AuthRequirement.Required, loadingToken);
                await ApplyWriteAsync(action, lease);
            }, cancellationToken);

        Task RunWriteWithLeaseAsync(Func<SessionLease, Task> action, SessionLease lease, CancellationToken cancellationToken) =>
            _loading.RunAsync(_ => ApplyWriteAsync(action, lease), cancellationToken);

        async Task ApplyWriteAsync(Func<SessionLease, Task> action, SessionLease lease)
        {
            lease.ThrowIfStale();
            if (!IsCurrentLibrary(lease))
                return;

            await action(lease);
            lease.ThrowIfStale();
            ApplySnapshot(_store.Snapshot);
        }

        void NotifyEmptyStates()
        {
            OnPropertyChanged(nameof(ShowsEmptyFavorites));
            OnPropertyChanged(nameof(ShowsEmptyPlaylists));
        }

        void NotifyPlaylistPermissionsChanged()
        {
            OnPropertyChanged(nameof(CanManageSelectedCollection));
            OnPropertyChanged(nameof(CanDeleteSelectedPlaylist));
            OnPropertyChanged(nameof(CanLeaveSelectedPlaylist));
        }

        void OnSnapshotChanged(LibrarySnapshot snapshot)
        {
            if (!_store.IsCurrentSnapshot(snapshot))
                return;

            _dispatcher.Post(() =>
            {
                if (_store.IsCurrentSnapshot(snapshot))
                    ApplySnapshot(snapshot);
            });
        }

        void ApplySnapshot(LibrarySnapshot snapshot)
        {
            if (!_store.IsCurrentSnapshot(snapshot))
                return;

            var identityChanged = _snapshot.AccountId != snapshot.AccountId;
            var hadPlaylists = HasPlaylists;
            var hadAlbums = HasAlbums;
            var oldPlaylists = Playlists.ToArray();
            _snapshot = snapshot;
            if (identityChanged)
            {
                SelectedCollection = null;
                Editor.ResetForIdentityChange();
                AlbumActionMessage = string.Empty;
            }

            _rows.ApplyLikeState(snapshot);
            MyTracks.Reconcile(_projection.ProjectTracks(MyTracks, snapshot.OwnedTracks, snapshot));
            FavoriteTracks.Reconcile(_projection.ProjectTracks(FavoriteTracks, snapshot.FavoriteTracks, snapshot));
            Playlists.Reconcile(_projection.ProjectPlaylists(Playlists, snapshot.Playlists));
            Albums.Reconcile(_projection.ProjectAlbums(Albums, snapshot.Albums));
            Collections.Reconcile(Playlists.Concat(Albums).ToArray());
            OwnedTracksChanged?.Invoke();
            FavoritesChanged?.Invoke();

            OnPropertyChanged(nameof(HasFavoriteTracks));
            NotifyEmptyStates();
            OnPropertyChanged(nameof(FavoriteTrackCount));
            OnPropertyChanged(nameof(FavoriteDurationText));
            OnPropertyChanged(nameof(FavoritesMetadataText));
            PlayFavoritesCommand.NotifyCanExecuteChanged();
            if (hadPlaylists != HasPlaylists)
            {
                OnPropertyChanged(nameof(HasPlaylists));
                OnPropertyChanged(nameof(ShowsPlaylistLinks));
            }

            if (hadAlbums != HasAlbums)
                OnPropertyChanged(nameof(HasAlbums));

            if (!oldPlaylists.SequenceEqual(Playlists, ReferenceEqualityComparer.Instance))
                PlaylistsChanged?.Invoke();

            Editor.NotifyLibraryItemsChanged();
            AddTrackToSelectedPlaylistCommand.NotifyCanExecuteChanged();
            RemoveTrackFromSelectedPlaylistCommand.NotifyCanExecuteChanged();
        }

        Func<int, int, CancellationToken, Task<Page<Track>>>? CreateTrackPageFetcher(CollectionViewModel collection)
        {
            var playlist = collection.Playlist;
            if (playlist != null)
                return (pageNumber, pageSize, token) =>
                    _api.Playlists.GetPlaylistTracksAsync(playlist.Id, pageNumber, pageSize, token);

            var album = collection.Album;
            if (album != null)
                return (pageNumber, pageSize, token) =>
                    _api.Albums.GetAlbumTracksAsync(album.Id, pageNumber, pageSize, token);

            return null;
        }

        async Task LoadCollectionTracksAsync(CollectionViewModel collection, IDisposable pending, SessionLease lease)
        {
            lease.ThrowIfStale();

            var mix = collection.Mix;
            if (mix != null)
            {
                var loadedMix = await Task.Run(() => _api.Listening.GetMixAsync(mix.Id, lease.Token), lease.Token);
                ShowCollectionTracks(collection, MixTracks.Resolve(loadedMix.Items, _snapshot), lease);
                return;
            }

            var fetchPage = CreateTrackPageFetcher(collection);
            if (fetchPage == null)
            {
                ShowCollectionTracks(collection, [], lease);
                return;
            }

            var firstPage = await Task.Run(
                () => PageCollector.FetchFirstPageAsync(fetchPage, lease.Token),
                lease.Token);

            if (!firstPage.HasNextPage || collection.Tracks.Count > 0)
            {
                await ShowRemainingTracksAsync(collection, firstPage, fetchPage, lease);
                return;
            }

            ShowCollectionTracks(collection, firstPage.Items, lease);
            pending.Dispose();

            var partialLoad = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _partialCollectionLoad = partialLoad;
            try
            {
                await ShowRemainingTracksAsync(collection, firstPage, fetchPage, lease);
            }
            finally
            {
                partialLoad.SetResult();
            }
        }

        async Task ShowRemainingTracksAsync(
            CollectionViewModel collection,
            Page<Track> firstPage,
            Func<int, int, CancellationToken, Task<Page<Track>>> fetchPage,
            SessionLease lease)
        {
            var tracks = await Task.Run(
                () => PageCollector.CollectRemainingAsync(firstPage, fetchPage, lease.Token),
                lease.Token);
            ShowCollectionTracks(collection, tracks, lease);
        }

        void ShowCollectionTracks(CollectionViewModel collection, IReadOnlyList<Track> tracks, SessionLease lease)
        {
            lease.ThrowIfStale();
            collection.Tracks.Reconcile(_projection.ProjectTracks(collection.Tracks, tracks, _snapshot));
            CollectionTracksChanged?.Invoke(collection);
        }

        async Task OpenCollectionAsync(CollectionViewModel? collection, SessionLease lease)
        {
            if (collection == null)
                return;

            lease.ThrowIfStale();
            using var pending = collection.TracksLoad.Begin(hasContent: collection.Tracks.Count > 0);
            SelectedCollection = collection;
            _navigation.Navigate(NativeRoute.Collection, recordHistory: true);
            _errors.Clear();

            await LoadCollectionTracksAsync(collection, pending, lease);
        }

        bool IsCurrentLibrary(SessionLease lease)
        {
            var snapshot = _store.Snapshot;
            return _store.IsCurrentSnapshot(snapshot)
                && snapshot.AccountId == lease.UserId
                && snapshot.SessionGeneration == lease.Generation;
        }

        bool HasPlaylist(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease)
            && _store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role != ResourceRole.None);

        bool HasAlbum(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease) && _store.Snapshot.Albums.Any(item => item.Id == id);

        bool HasOwnedTrack(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease)
            && _store.Snapshot.OwnedTracks.Any(item => item.Id == id && item.OwnerUserId == lease.UserId);
    }
}
