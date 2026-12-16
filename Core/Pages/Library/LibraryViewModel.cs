using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class LibraryViewModel : ObservableObject, IDisposable, ITrackActions, ICollectionActions
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly LibraryStore _store;

        readonly TrackLibraryService _tracks;

        readonly PlaylistLibraryService _playlists;

        readonly AlbumLibraryService _albums;

        readonly IUiDispatcher _dispatcher;

        readonly TimeProvider _time;

        readonly INavigationService _navigation;

        readonly ILibraryPlayback _playback;

        readonly ILibraryShell _shell;

        readonly LibraryProjection _projection;

        LibrarySnapshot _snapshot;

        CollectionViewModel? _selectedCollection;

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
            ILibraryPlayback playback,
            ILibraryShell shell,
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
            _playback = playback;
            _shell = shell;
            _snapshot = store.Snapshot;
            _projection = new LibraryProjection(api, this, this, shell);

            var playlistEditor = new PlaylistEditorViewModel(this, new CoAuthorEditorViewModel(api, session, time));
            var albumEditor = new AlbumEditorViewModel(this);
            var trackEditor = new TrackEditorViewModel(this, CancelEditor, new CoAuthorEditorViewModel(api, session, time));
            Editor = new LibraryEditorViewModel(
                navigation,
                () => _shell.IsLoading,
                collection => SelectedCollection = collection,
                collection => CanEditPlaylist(collection.Playlist),
                session,
                _albums.ResetCreationBlock,
                () => OnPropertyChanged(nameof(IsAlbumCreationBlocked)),
                playlistEditor,
                albumEditor,
                trackEditor);

            PlayFavoritesCommand = new AsyncRelayCommand(() => _playback.PlayFavoritesAsync(), () => HasFavoriteTracks);
            DeleteTrackCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(
                (item, cancellationToken) => item == null
                    ? Task.CompletedTask
                    : DeleteTrackAsync(item.Id, cancellationToken),
                item => item != null && MyTracks.Contains(item));
            AddTrackToSelectedPlaylistCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(
                (item, cancellationToken) => SelectedCollection?.Playlist != null && item != null
                    ? AddTrackToPlaylistAsync(SelectedCollection.Playlist.Id, item.Id, cancellationToken)
                    : Task.CompletedTask,
                _ => CanManageSelectedCollection);
            RemoveTrackFromSelectedPlaylistCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(
                (item, cancellationToken) => SelectedCollection?.Playlist != null && item != null
                    ? RemoveTrackFromPlaylistAsync(SelectedCollection.Playlist.Id, item.Id, cancellationToken)
                    : Task.CompletedTask,
                _ => CanManageSelectedCollection);

            ContentLoad.PropertyChanged += (_, _) => NotifyEmptyStates();
            store.SnapshotChanged += OnSnapshotChanged;
            ApplySnapshot(_snapshot);
        }

        public event Action? PlaylistsChanged;

        // Raised once per snapshot, after the favorites are reconciled, so views refresh once instead of per item.
        public event Action? FavoritesChanged;

        // Raised once after a collection's tracks are reconciled, for the same reason.
        public event Action<CollectionViewModel>? CollectionTracksChanged;

        internal event Action? OwnedTracksChanged;

        internal event Action<Track>? TrackChanged;

        public LibraryEditorViewModel Editor { get; }

        public ObservableCollection<TrackViewModel> FavoriteTracks { get; } = [];

        public ObservableCollection<TrackViewModel> MyTracks { get; } = [];

        public ObservableCollection<CollectionViewModel> Collections { get; } = [];

        public ObservableCollection<CollectionViewModel> Playlists { get; } = [];

        public ObservableCollection<CollectionViewModel> Albums { get; } = [];

        public BatchedObservableCollection<AvailableGenre> AvailableGenres { get; } = [];

        public int FavoriteTrackCount => FavoriteTracks.Count;

        public string FavoriteDurationText => FormatDuration(FavoriteTracks);

        // The compact web header writes the seconds without padding, unlike the desktop collection header.
        public string FavoritesMetadataText => FormatCompactMetadata(FavoriteTracks);

        public bool HasFavoriteTracks => FavoriteTracks.Count > 0;

        public bool HasPlaylists => Playlists.Count > 0;

        public bool HasAlbums => Albums.Count > 0;

        // An empty state is only true once the content has loaded.
        public bool ShowsEmptyFavorites => !HasFavoriteTracks && !ContentLoad.IsPending;

        public bool ShowsEmptyPlaylists => !HasPlaylists && !ContentLoad.IsPending;

        void NotifyEmptyStates()
        {
            OnPropertyChanged(nameof(ShowsEmptyFavorites));
            OnPropertyChanged(nameof(ShowsEmptyPlaylists));
        }

        public string? CurrentAccountId => _session.AccountId;

        public string AccountName => _session.CurrentUser?.Name ?? (_session.IsConfigured ? "Not signed in" : "Sign in unavailable");

        public bool IsLoading => _shell.IsLoading;

        public string ErrorMessage => _shell.ErrorMessage;

        public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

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
                if (SetProperty(ref _selectedCollection, value))
                    NotifyPlaylistPermissionsChanged();
            }
        }

        public bool CanManageSelectedCollection => CanEditPlaylist(SelectedCollection?.Playlist);

        public bool CanDeleteSelectedPlaylist => CanEditPlaylist(SelectedCollection?.Playlist)
            && SelectedCollection?.Playlist?.Role != ResourceRole.CoAuthor;

        public bool CanLeaveSelectedPlaylist => CanEditPlaylist(SelectedCollection?.Playlist)
            && SelectedCollection?.Playlist?.Role == ResourceRole.CoAuthor;

        internal bool CanEditPlaylist(Playlist? playlist) =>
            _session.CurrentUser != null
            && playlist != null
            && Playlists.Any(item => item.Playlist?.Id == playlist.Id && item.Playlist.Role != ResourceRole.None);

        void NotifyPlaylistPermissionsChanged()
        {
            OnPropertyChanged(nameof(CanManageSelectedCollection));
            OnPropertyChanged(nameof(CanDeleteSelectedPlaylist));
            OnPropertyChanged(nameof(CanLeaveSelectedPlaylist));
        }

        public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel> DeleteTrackCommand { get; }

        public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel> AddTrackToSelectedPlaylistCommand { get; }

        public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel> RemoveTrackFromSelectedPlaylistCommand { get; }

        public AsyncRelayCommand PlayFavoritesCommand { get; }

        public bool CanSelectQueueEntry => _playback.CanControlPlayback;

        public TrackViewModel CreateTrackViewModel(Track track) => _projection.CreateTrack(_snapshot, track, queueEntryId: null);

        public TrackViewModel CreateQueueTrackViewModel(Track track, Guid queueEntryId) =>
            _projection.CreateTrack(_snapshot, track, queueEntryId);

        public Task PlayAsync(TrackViewModel track) => _playback.PlayTrackAsync(track);

        public Task PlayAsync(CollectionViewModel collection, CancellationToken cancellationToken) =>
            _playback.PlayCollectionAsync(collection, cancellationToken);

        public Task OpenAsync(CollectionViewModel collection, CancellationToken cancellationToken) =>
            OpenCollectionAsync(collection, cancellationToken);

        public Task SelectQueueEntryAsync(Guid queueEntryId) => _playback.SelectQueueEntryAsync(queueEntryId);

        public CollectionViewModel CreateAlbumViewModel(Album album) => _projection.CreateAlbum(album);

        public CollectionViewModel CreatePlaylistViewModel(Playlist playlist, int? count) =>
            _projection.CreatePlaylist(playlist, count);

        public bool IsLiked(Guid trackId) => _snapshot.IsLiked(trackId);

        public SessionLease CaptureWriteLease(CancellationToken token) => _session.Capture(requireSignedIn: true, token);

        public void ApplyCurrentSnapshot() => ApplySnapshot(_store.Snapshot);

        public async Task LoadAvailableGenresAsync(CancellationToken cancellationToken)
        {
            if (AvailableGenres.Count > 0)
                return;

            await _shell.RunLoadingAsync(async token =>
            {
                using var lease = _session.Capture(requireSignedIn: false, token);
                var genres = await _api.Tracks.GetAvailableGenresAsync(lease.Token);
                lease.ThrowIfStale();
                AvailableGenres.ReplaceAll(genres);
            }, cancellationToken);
        }

        void CancelEditor()
        {
            _navigation.Navigate(NativeRoute.Music, recordHistory: false);
        }

        public void NotifyApplicationLoadingChanged()
        {
            OnPropertyChanged(nameof(IsLoading));
            Editor.NotifyApplicationLoadingChanged();
        }

        public void NotifyErrorChanged()
        {
            OnPropertyChanged(nameof(ErrorMessage));
            OnPropertyChanged(nameof(HasError));
        }

        public void NotifySessionChanged()
        {
            OnPropertyChanged(nameof(CurrentAccountId));
            OnPropertyChanged(nameof(AccountName));
            NotifyPlaylistPermissionsChanged();
        }

        public PendingLoad ContentLoad { get; } = new PendingLoad();

        public bool IsContentLoaded => _store.Snapshot.IsLoaded;

        public async Task<Exception?> RefreshAsync(SessionLease lease)
        {
            using var pending = ContentLoad.Begin(hasContent: IsContentLoaded);
            var error = await _store.RefreshAsync(lease);
            lease.ThrowIfStale();
            ApplySnapshot(_store.Snapshot);

            return error;
        }

        public Task OpenCollectionAsync(CollectionViewModel? collection, CancellationToken cancellationToken)
        {
            if (collection == null)
                return Task.CompletedTask;

            return _shell.RunPageLoadingAsync(async token =>
            {
                using var lease = _session.Capture(requireSignedIn: false, token);
                await OpenCollectionAsync(collection, lease);
            }, cancellationToken);
        }

        public Task CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken token) => RunWriteAsync(async lease =>
        {
            var result = await _playlists.CreateAsync(lease, request);
            FinishPlaylistEdit();
            if (result.RefreshError != null)
                _shell.SetError(result.RefreshError);
        }, suppliedLease: null, token);

        public Task CreatePlaylistWithCoverAsync(
            string name,
            string? description,
            PlaylistVisibility visibility,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            var result = await _playlists.CreateWithCoverAsync(lease, name, description, visibility, picture, content);
            FinishPlaylistEdit();
            if (result.RefreshError != null)
                _shell.SetError(result.RefreshError);
        }, suppliedLease: null, token);

        public Task ChangePlaylistAsync(
            Guid id,
            ChangePlaylistRequest request,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, id))
                return;

            var result = await _playlists.ChangeAsync(lease, id, request);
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
                _shell.SetError(result.RefreshError);
        }, suppliedLease: null, token);

        public Task ChangePlaylistWithCoverAsync(
            Guid id,
            ChangePlaylistRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, id))
                return;

            var result = await _playlists.ChangeWithCoverAsync(lease, id, request, picture, content);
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
                _shell.SetError(result.RefreshError);
        }, suppliedLease: null, token);

        public async Task DeletePlaylistAsync(Guid id, CancellationToken token)
        {
            using var lease = CaptureWriteLease(token);
            await DeletePlaylistAsync(id, lease);
        }

        public Task DeletePlaylistAsync(Guid id, SessionLease lease) => RunWriteAsync(async _ =>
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

        internal Task LeavePlaylistAsync(Guid id, CancellationToken token) => RunWriteAsync(async lease =>
        {
            var userId = lease.UserId;
            if (userId == null || !HasPlaylist(lease, id)
                || !_store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role == ResourceRole.CoAuthor))
                return;

            await _api.CoAuthors.RemoveAsync(CoAuthorResource.PlayList, id, userId, lease.Token);
            lease.ThrowIfStale();
            var refresh = await _store.RefreshPlaylistsAsync(lease);
            lease.ThrowIfStale();
            SelectedCollection = null;
            ApplySnapshot(_store.Snapshot);
            _navigation.Navigate(NativeRoute.Library, recordHistory: true);
            if (refresh.Error != null)
                _shell.SetError(refresh.Error);
        }, suppliedLease: null, token);

        public Task AddTrackToPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await _playlists.AddTrackAsync(lease, playlistId, trackId);
            await OpenCollectionAsync(Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId), lease);
        }, suppliedLease: null, token);

        public Task RemoveTrackFromPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await _playlists.RemoveTrackAsync(lease, playlistId, trackId);
            await OpenCollectionAsync(Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId), lease);
        }, suppliedLease: null, token);

        public Task AddAlbumToPlaylistAsync(
            Guid albumId,
            Guid playlistId,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            AlbumActionMessage = string.Empty;

            var album = Albums.FirstOrDefault(p => p.Album?.Id == albumId)?.Album
                ?? throw new InvalidOperationException("The album is no longer in your library.");
            var playlist = Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId)?.Playlist
                ?? throw new InvalidOperationException("The playlist is no longer in your library.");

            var count = await _playlists.AddAlbumAsync(lease, playlistId, albumId);
            AlbumActionMessage = count == 0
                ? $"«{album.Title}» ya estaba en «{playlist.Name}»."
                : $"Se añadió «{album.Title}» a «{playlist.Name}».";
        }, suppliedLease: null, token);

        public Task UploadTrackAsync(
            TrackUploadRequest request,
            bool navigateToMusic,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            await _tracks.UploadAsync(lease, request);
            if (navigateToMusic)
                _navigation.Navigate(NativeRoute.Music, recordHistory: true);
        }, suppliedLease: null, token);

        public Task SubmitUploadAsync(TrackUploadRequest request, CancellationToken token) =>
            UploadTrackAsync(request, navigateToMusic: true, token);

        public Task ChangeTrackAsync(Guid id, ChangeTrackRequest request, CancellationToken token) =>
            RunWriteAsync(async lease =>
            {
                var track = await _tracks.ChangeAsync(lease, id, request);
                TrackChanged?.Invoke(track);
            }, suppliedLease: null, token);

        public Task ChangeTrackWithCoverAsync(
            Guid id,
            ChangeTrackRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken token) =>
            RunWriteAsync(
                async lease =>
                {
                    var track = await _tracks.ChangeWithCoverAsync(lease, id, request, picture, content);
                    TrackChanged?.Invoke(track);
                },
                suppliedLease: null,
                token);

        public Task DeleteTrackAsync(Guid id, CancellationToken token) => RunWriteAsync(async lease =>
        {
            if (HasOwnedTrack(lease, id))
                await _tracks.DeleteAsync(lease, id);
        }, suppliedLease: null, token);

        internal Task DeleteMusicTrackAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                if (track.Track.OwnerUserId == lease.UserId)
                    await _tracks.DeleteAsync(lease, track.Id);
            }, suppliedLease: null, cancellationToken);

        public Task LoadAllOwnedTracksAsync(CancellationToken cancellationToken) => _shell.RunLoadingAsync(async token =>
        {
            using var lease = _session.Capture(requireSignedIn: true, token);
            await _store.LoadAllOwnedTracksAsync(lease);
        }, cancellationToken);

        public Task CreateAlbumWithCoverAsync(
            string title,
            string? description,
            int? year,
            PictureUploadRequest picture,
            Stream content,
            IReadOnlyCollection<Guid>? selected,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            var trackIds = selected
                ?? MyTracks
                    .Where(track => track.IsAlbumTrackSelected)
                    .Select(track => track.Id)
                    .ToArray();
            var result = await _albums.CreateWithCoverAsync(lease, title, description, year, picture, content, trackIds);
            OnPropertyChanged(nameof(IsAlbumCreationBlocked));
            if (result.OutcomeUnknown)
            {
                _shell.SetError(new InvalidOperationException(
                    $"Album creation could not be confirmed. Check your library before starting a new album form. {result.Error?.Message}",
                    result.Error));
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
                    ? $"The album was created, but not all selected tracks could be added. The album has been opened so you can review it. {result.Error.Message}"
                    : $"The album was created, but not all selected tracks could be added. Library refresh failed: {result.RefreshError.Message}";
                _shell.SetError(new InvalidOperationException(message, result.Error));
                return;
            }

            Editor.FinishAlbumCreation();
            _navigation.Navigate(NativeRoute.Albums, recordHistory: true);
            if (result.RefreshError != null)
                _shell.SetError(result.RefreshError);
        }, suppliedLease: null, token);

        public Task ChangeAlbumAsync(
            Guid id,
            ChangeAlbumRequest request,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            if (HasAlbum(lease, id))
                await _albums.ChangeAsync(lease, id, request);
        }, suppliedLease: null, token);

        public Task ChangeAlbumWithCoverAsync(
            Guid id,
            ChangeAlbumRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken token) => RunWriteAsync(async lease =>
        {
            if (HasAlbum(lease, id))
                await _albums.ChangeWithCoverAsync(lease, id, request, picture, content);
        }, suppliedLease: null, token);

        public Task DeleteAlbumAsync(Guid id, CancellationToken token) => RunWriteAsync(async lease =>
        {
            if (HasAlbum(lease, id))
                await _albums.DeleteAsync(lease, id);
        }, suppliedLease: null, token);

        public Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken token) =>
            RunWriteAsync(async lease => await _albums.AddTrackAsync(lease, albumId, trackId), suppliedLease: null, token);

        public Task RemoveTrackFromAlbumAsync(Guid albumId, Guid trackId, CancellationToken token) =>
            RunWriteAsync(async lease => await _albums.RemoveTrackAsync(lease, albumId, trackId), suppliedLease: null, token);

        public SearchDebouncer CreateSearchDebouncer(Action refresh) => new SearchDebouncer(_time, _dispatcher, refresh);

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _store.SnapshotChanged -= OnSnapshotChanged;
        }

        Task RunWriteAsync(
            Func<SessionLease, Task> action,
            SessionLease? suppliedLease,
            CancellationToken token) => _shell.RunLoadingAsync(async loadingToken =>
        {
            var lease = suppliedLease ?? _session.Capture(requireSignedIn: true, loadingToken);
            try
            {
                lease.ThrowIfStale();
                if (!IsCurrentLibrary(lease))
                    return;

                await action(lease);
                lease.ThrowIfStale();
                ApplySnapshot(_store.Snapshot);
            }
            finally
            {
                if (suppliedLease == null)
                    lease.Dispose();
            }
        }, token);

        public async Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            await RunWriteAsync(async lease =>
        {
            var liked = await _store.ToggleLikeAsync(lease, track.Track);
            lease.ThrowIfStale();
            _projection.SetLikeState(track.Id, liked);
        }, suppliedLease: null, cancellationToken);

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

            _projection.ApplyLikeState(snapshot);
            _snapshot = snapshot;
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
                OnPropertyChanged(nameof(HasPlaylists));

            if (hadAlbums != HasAlbums)
                OnPropertyChanged(nameof(HasAlbums));

            if (!oldPlaylists.SequenceEqual(Playlists, ReferenceEqualityComparer.Instance))
                PlaylistsChanged?.Invoke();

            Editor.NotifyLibraryItemsChanged();
            AddTrackToSelectedPlaylistCommand.NotifyCanExecuteChanged();
            RemoveTrackFromSelectedPlaylistCommand.NotifyCanExecuteChanged();
        }

        async Task<IReadOnlyList<Track>> LoadMixTracksAsync(Guid id, CancellationToken token)
        {
            var mix = await _api.Listening.GetMixAsync(id, token);

            return await Task.WhenAll(mix.Items.Select(item => _api.Tracks.GetTrackAsync(item.TrackId, token)));
        }

        async Task LoadCollectionTracksAsync(CollectionViewModel? collection, SessionLease lease)
        {
            if (collection == null)
                return;

            lease.ThrowIfStale();

            var playlist = collection.Playlist;
            var album = collection.Album;
            var mix = collection.Mix;

            IReadOnlyList<Track> loaded = playlist != null
                ? await FetchPagesAsync(page => _api.Playlists.GetPlaylistTracksAsync(playlist.Id, page, 50, lease.Token))
                : album != null
                    ? await FetchPagesAsync(page => _api.Albums.GetAlbumTracksAsync(album.Id, page, 50, lease.Token))
                    : mix != null
                        ? await LoadMixTracksAsync(mix.Id, lease.Token)
                        : [];

            lease.ThrowIfStale();
            collection.Tracks.Reconcile(_projection.ProjectTracks(collection.Tracks, loaded, _snapshot));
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
            _shell.ClearError();

            await LoadCollectionTracksAsync(collection, lease);
        }

        void FinishPlaylistEdit()
        {
            Editor.FinishPlaylistEdit();
        }

        bool IsCurrentLibrary(SessionLease lease)
        {
            var snapshot = _store.Snapshot;
            return _store.IsCurrentSnapshot(snapshot)
                && snapshot.AccountId == lease.UserId
                && snapshot.SessionGeneration == lease.Generation;
        }

        bool HasPlaylist(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease) && _store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role != ResourceRole.None);

        bool HasAlbum(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease) && _store.Snapshot.Albums.Any(item => item.Id == id);

        bool HasOwnedTrack(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease)
            && _store.Snapshot.OwnedTracks.Any(item => item.Id == id && item.OwnerUserId == lease.UserId);

        static string FormatCompactMetadata(IReadOnlyCollection<TrackViewModel> tracks)
        {
            var songs = tracks.Count == 1 ? "1 song" : $"{tracks.Count} songs";
            if (tracks.Count == 0)
                return songs;

            var seconds = (int)tracks.Sum(track => Math.Max(0, track.Track.Duration));
            return $"{songs} · {seconds / 60} min {seconds % 60} s · Public";
        }

        static string FormatDuration(IEnumerable<TrackViewModel> tracks)
        {
            var seconds = (int)tracks.Sum(t => Math.Max(0, t.Track.Duration));
            return $"{seconds / 60} min {seconds % 60:00} s";
        }

        static async Task<IReadOnlyList<T>> FetchPagesAsync<T>(Func<int, Task<Page<T>>> fetch)
        {
            var items = new List<T>();
            for (var pageNumber = 1; pageNumber <= 1000; pageNumber++)
            {
                var page = await fetch(pageNumber);
                if (page.PageNumber != pageNumber || page.HasNextPage && page.Items.Count == 0)
                    throw new InvalidDataException("The Musify API returned an invalid page sequence.");

                items.AddRange(page.Items);
                if (!page.HasNextPage)
                    return items;
            }

            throw new InvalidDataException("The Musify API returned more than 1000 pages.");
        }

    }
}
