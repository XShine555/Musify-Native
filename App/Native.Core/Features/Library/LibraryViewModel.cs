using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Api;
using Native.Core.Features.Editors;
using Native.Core.Models.Albums;
using Native.Core.Models.Playlists;
using Native.Core.Models.Shared;
using Native.Core.Models.Tracks;
using Native.Core.Models.Uploads;
using Native.Core.Services.Navigation;
using Native.Core.Services.Ui;
using Native.Core.Shared;
using Native.Core.State.Library;
using Native.Core.State.Session;
using Native.Core.ViewModels;

namespace Native.Core.Features.Library
{
    public sealed class LibraryViewModel : ObservableObject, IDisposable
    {
        private readonly MusifyApiClient? _api;

        private readonly SessionState _session;

        private readonly LibraryStore _store;

        private readonly TrackLibraryService _tracks;

        private readonly PlaylistLibraryService _playlists;

        private readonly AlbumLibraryService _albums;

        private readonly IUiDispatcher _dispatcher;

        private readonly INavigationService _navigation;

        private readonly Func<Func<CancellationToken, Task>, CancellationToken, Task> _runLoading;

        private readonly Action<Exception> _setError;

        private readonly Action _clearError;

        private readonly Func<string> _getErrorMessage;

        private readonly Func<bool> _isApplicationLoading;

        private readonly LibraryProjection _projection;

        private LibrarySnapshot _snapshot;

        private CollectionViewModel? _selectedCollection;

        private string _albumActionMessage = string.Empty;

        private bool _disposed;

        public LibraryViewModel(
            MusifyApiClient? api,
            SessionState session,
            LibraryStore store,
            TrackLibraryService tracks,
            PlaylistLibraryService playlists,
            AlbumLibraryService albums,
            IUiDispatcher dispatcher,
            INavigationService navigation,
            Func<Func<CancellationToken, Task>, CancellationToken, Task> runLoading,
            Action<Exception> setError,
            Action clearError,
            Func<string> getErrorMessage,
            Func<TrackViewModel, Task> playTrack,
            Func<CollectionViewModel, Task> playCollection,
            Func<string, string?> artistForOwner,
            Func<Task> playFavorites,
            Func<bool> isApplicationLoading)
        {
            _api = api;
            _session = session;
            _store = store;
            _tracks = tracks;
            _playlists = playlists;
            _albums = albums;
            _dispatcher = dispatcher;
            _navigation = navigation;
            _runLoading = runLoading;
            _setError = setError;
            _clearError = clearError;
            _getErrorMessage = getErrorMessage;
            _isApplicationLoading = isApplicationLoading;
            _snapshot = store.Snapshot;
            _projection = new LibraryProjection(
                api,
                playTrack,
                ToggleLikeAsync,
                OpenCollectionAsync,
                playCollection,
                artistForOwner);

            var playlistEditor = new PlaylistEditorViewModel(this);
            var albumEditor = new AlbumEditorViewModel(this);
            var trackEditor = new TrackEditorViewModel(this, () => Editor.CancelEditorCommand.Execute(null));
            Editor = new LibraryEditorViewModel(
                navigation,
                isApplicationLoading,
                () => MyTracks,
                collection => SelectedCollection = collection,
                collection => Playlists.Any(item => item.Playlist?.Id == collection.Playlist?.Id),
                _albums.ResetCreationBlock,
                () => OnPropertyChanged(nameof(IsAlbumCreationBlocked)),
                playlistEditor,
                albumEditor,
                trackEditor);

            PlayFavoritesCommand = new Native.Core.Shared.AsyncRelayCommand(playFavorites, () => HasFavoriteTracks);
            DeleteTrackCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(
                item => item is null ? Task.CompletedTask : DeleteTrackAsync(item.Id, token: CancellationToken.None),
                item => item is not null && MyTracks.Contains(item));
            AddTrackToSelectedPlaylistCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(
                item => SelectedCollection?.Playlist is { } p && item is not null
                    ? AddTrackToPlaylistAsync(p.Id, item.Id, token: CancellationToken.None)
                    : Task.CompletedTask,
                _ => CanManageSelectedCollection);
            RemoveTrackFromSelectedPlaylistCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(
                item => SelectedCollection?.Playlist is { } p && item is not null
                    ? RemoveTrackFromPlaylistAsync(p.Id, item.Id, token: CancellationToken.None)
                    : Task.CompletedTask,
                _ => CanManageSelectedCollection);

            store.SnapshotChanged += OnSnapshotChanged;
            ApplySnapshot(_snapshot);
        }

        public event Action? PlaylistsChanged;

        public LibraryEditorViewModel Editor { get; }

        public ObservableCollection<TrackViewModel> FavoriteTracks { get; } = [];

        public ObservableCollection<TrackViewModel> MyTracks { get; } = [];

        public ObservableCollection<CollectionViewModel> Collections { get; } = [];

        public ObservableCollection<CollectionViewModel> Playlists { get; } = [];

        public ObservableCollection<CollectionViewModel> Albums { get; } = [];

        public ObservableCollection<AvailableGenre> AvailableGenres { get; } = [];

        public int FavoriteTrackCount => FavoriteTracks.Count;

        public string FavoriteDurationText => FormatDuration(FavoriteTracks);

        public string FavoritesMetadataText => $"{FavoriteTrackCount} songs· {FavoriteDurationText} · Public";

        public bool HasFavoriteTracks => FavoriteTracks.Count > 0;

        public bool HasPlaylists => Playlists.Count > 0;

        public bool HasAlbums => Albums.Count > 0;

        public string? CurrentAccountId => _session.AccountId;

        public string AccountName => _session.CurrentUser?.Name ?? (_session.IsConfigured ? "Not signed in" : "Sign in unavailable");

        public bool IsLoading => _isApplicationLoading();

        public string ErrorMessage => _getErrorMessage();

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
                    OnPropertyChanged(nameof(CanManageSelectedCollection));
            }
        }

        public bool CanManageSelectedCollection =>
            _session.CurrentUser is not null
            && SelectedCollection?.Playlist is { } p
            && Playlists.Any(item => item.Playlist?.Id == p.Id);

        public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel> DeleteTrackCommand { get; }

        public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel> AddTrackToSelectedPlaylistCommand { get; }

        public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel> RemoveTrackFromSelectedPlaylistCommand { get; }

        public Native.Core.Shared.AsyncRelayCommand PlayFavoritesCommand { get; }

        public TrackViewModel CreateTrackViewModel(
            Track track,
            Func<TrackViewModel, Task>? play,
            Guid? queueEntryId,
            Func<Guid, Task>? selectQueueEntry,
            Func<bool>? canSelectQueueEntry)
            => _projection.CreateTrack(_snapshot, track, queueEntryId, selectQueueEntry, canSelectQueueEntry, play);

        public CollectionViewModel CreateAlbumViewModel(Album album) => _projection.CreateAlbum(album);

        public CollectionViewModel CreatePlaylistViewModel(Playlist playlist, int? count) =>
            _projection.CreatePlaylist(playlist, count);

        public bool IsLiked(Guid trackId) => _snapshot.IsLiked(trackId);

        public SessionLease CaptureWriteLease(CancellationToken token) => _session.Capture(token, requireSignedIn: true);

        public void ApplyCurrentSnapshot() => ApplySnapshot(_store.Snapshot);

        public async Task LoadAvailableGenresAsync()
        {
            if (_api is null || AvailableGenres.Count > 0)
                return;

            await _runLoading(async token =>
            {
                using var lease = _session.Capture(token, requireSignedIn: false);
                var genres = await _api.Tracks.GetAvailableGenresAsync(lease.Token);
                lease.ThrowIfStale();
                Replace(AvailableGenres, genres);
            }, CancellationToken.None);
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
            OnPropertyChanged(nameof(CanManageSelectedCollection));
        }

        public async Task<Exception?> RefreshAsync(SessionLease lease)
        {
            var error = await _store.RefreshAsync(lease);
            lease.ThrowIfStale();
            ApplySnapshot(_store.Snapshot);

            return error;
        }

        public Task OpenCollectionAsync(CollectionViewModel? collection)
        {
            if (collection is null)
                return Task.CompletedTask;

            return _runLoading(async token =>
            {
                using var lease = _session.Capture(token, requireSignedIn: false);
                await OpenCollectionAsync(collection, lease);
            }, CancellationToken.None);
        }

        public Task CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken token) => RunWrite(async lease =>
        {
            var result = await _playlists.CreateAsync(lease, request);
            FinishPlaylistEdit();
            if (result.RefreshError is not null)
                _setError(result.RefreshError);
        }, token, suppliedLease: null);

        public Task CreatePlaylistWithCoverAsync(
            string name,
            string? description,
            string visibility,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken token) => RunWrite(async lease =>
        {
            var result = await _playlists.CreateWithCoverAsync(lease, name, description, visibility, picture, content);
            FinishPlaylistEdit();
            if (result.RefreshError is not null)
                _setError(result.RefreshError);
        }, token, suppliedLease: null);

        public Task ChangePlaylistAsync(
            Guid id,
            ChangePlaylistRequest request,
            CancellationToken token) => RunWrite(async lease =>
        {
            if (!HasPlaylist(lease, id))
                return;

            var result = await _playlists.ChangeAsync(lease, id, request);
            ApplySnapshot(_store.Snapshot);
            var item = Playlists.FirstOrDefault(p => p.Playlist?.Id == id);
            if (item is null)
            {
                _store.UpsertPlaylistUnderLease(lease, result.Playlist);
                ApplySnapshot(_store.Snapshot);
                item = Playlists.First(p => p.Playlist?.Id == id);
            }

            await OpenCollectionAsync(item, lease);
            if (result.RefreshError is not null)
                _setError(result.RefreshError);
        }, token, suppliedLease: null);

        public Task ChangePlaylistWithCoverAsync(
            Guid id,
            ChangePlaylistRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken token) => RunWrite(async lease =>
        {
            if (!HasPlaylist(lease, id))
                return;

            var result = await _playlists.ChangeWithCoverAsync(lease, id, request, picture, content);
            ApplySnapshot(_store.Snapshot);
            var item = Playlists.FirstOrDefault(p => p.Playlist?.Id == id);
            if (item is null)
            {
                _store.UpsertPlaylistUnderLease(lease, result.Playlist);
                ApplySnapshot(_store.Snapshot);
                item = Playlists.First(p => p.Playlist?.Id == id);
            }

            await OpenCollectionAsync(item, lease);
            if (result.RefreshError is not null)
                _setError(result.RefreshError);
        }, token, suppliedLease: null);

        public async Task DeletePlaylistAsync(Guid id, CancellationToken token)
        {
            using var lease = CaptureWriteLease(token);
            await DeletePlaylistAsync(id, lease);
        }

        public Task DeletePlaylistAsync(Guid id, SessionLease lease) => RunWrite(async _ =>
        {
            if (!HasPlaylist(lease, id))
                return;

            lease.ThrowIfStale();
            await _playlists.DeleteAsync(lease, id);
            lease.ThrowIfStale();

            SelectedCollection = null;
            _navigation.Navigate(NativeRoute.Library, recordHistory: true);
        }, lease.Token, lease);

        public Task AddTrackToPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken token) => RunWrite(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await _playlists.AddTrackAsync(lease, playlistId, trackId);
            await OpenCollectionAsync(Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId), lease);
        }, token, suppliedLease: null);

        public Task RemoveTrackFromPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken token) => RunWrite(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await _playlists.RemoveTrackAsync(lease, playlistId, trackId);
            await OpenCollectionAsync(Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId), lease);
        }, token, suppliedLease: null);

        public Task AddAlbumToPlaylistAsync(
            Guid albumId,
            Guid playlistId,
            CancellationToken token) => RunWrite(async lease =>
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
        }, token, suppliedLease: null);

        public Task UploadTrackAsync(
            TrackUploadRequest request,
            CancellationToken token,
            bool navigateToMusic) => RunWrite(async lease =>
        {
            await _tracks.UploadAsync(lease, request);
            if (navigateToMusic)
                _navigation.Navigate(NativeRoute.Music, recordHistory: true);
        }, token, suppliedLease: null);

        public Task SubmitUploadAsync(TrackUploadRequest request, CancellationToken token) =>
            UploadTrackAsync(request, token, navigateToMusic: true);

        public Task ChangeTrackAsync(Guid id, ChangeTrackRequest request, CancellationToken token) =>
            RunWrite(async lease => await _tracks.ChangeAsync(lease, id, request), token, suppliedLease: null);

        public Task ChangeTrackWithCoverAsync(
            Guid id,
            ChangeTrackRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken token) =>
            RunWrite(
                async lease => await _tracks.ChangeWithCoverAsync(lease, id, request, picture, content),
                token,
                suppliedLease: null);

        public Task DeleteTrackAsync(Guid id, CancellationToken token) => RunWrite(async lease =>
        {
            if (HasOwnedTrack(lease, id))
                await _tracks.DeleteAsync(lease, id);
        }, token, suppliedLease: null);

        public Task CreateAlbumWithCoverAsync(
            string title,
            string? description,
            int? year,
            PictureUploadRequest picture,
            Stream content,
            IReadOnlyCollection<Guid>? selected,
            CancellationToken token) => RunWrite(async lease =>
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
                _setError(new InvalidOperationException(
                    $"Album creation could not be confirmed. Check your library before starting a new album form. {result.Error?.Message}",
                    result.Error));
                return;
            }

            foreach (var track in MyTracks)
                track.IsAlbumTrackSelected = false;

            if (result.Error is not null)
            {
                var collection = result.Album is null
                    ? null
                    : Albums.FirstOrDefault(item => item.Album?.Id == result.Album.Id);
                if (collection is null)
                    _navigation.Navigate(NativeRoute.Albums, recordHistory: true);
                else
                    await OpenCollectionAsync(collection);

                var message = result.RefreshError is null
                    ? $"The album was created, but not all selected tracks could be added. The album has been opened so you can review it. {result.Error.Message}"
                    : $"The album was created, but not all selected tracks could be added. Library refresh failed: {result.RefreshError.Message}";
                _setError(new InvalidOperationException(message, result.Error));
                return;
            }

            Editor.FinishAlbumCreation();
            _navigation.Navigate(NativeRoute.Albums, recordHistory: true);
            if (result.RefreshError is not null)
                _setError(result.RefreshError);
        }, token, suppliedLease: null);

        public Task ChangeAlbumAsync(
            Guid id,
            ChangeAlbumRequest request,
            CancellationToken token) => RunWrite(async lease =>
        {
            if (HasAlbum(lease, id))
                await _albums.ChangeAsync(lease, id, request);
        }, token, suppliedLease: null);

        public Task ChangeAlbumWithCoverAsync(
            Guid id,
            ChangeAlbumRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken token) => RunWrite(async lease =>
        {
            if (HasAlbum(lease, id))
                await _albums.ChangeWithCoverAsync(lease, id, request, picture, content);
        }, token, suppliedLease: null);

        public Task DeleteAlbumAsync(Guid id, CancellationToken token) => RunWrite(async lease =>
        {
            if (HasAlbum(lease, id))
                await _albums.DeleteAsync(lease, id);
        }, token, suppliedLease: null);

        public Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken token) =>
            RunWrite(async lease => await _albums.AddTrackAsync(lease, albumId, trackId), token, suppliedLease: null);

        public Task RemoveTrackFromAlbumAsync(Guid albumId, Guid trackId, CancellationToken token) =>
            RunWrite(async lease => await _albums.RemoveTrackAsync(lease, albumId, trackId), token, suppliedLease: null);

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _store.SnapshotChanged -= OnSnapshotChanged;
        }

        private Task RunWrite(
            Func<SessionLease, Task> action,
            CancellationToken token,
            SessionLease? suppliedLease) => _runLoading(async loadingToken =>
        {
            var lease = suppliedLease ?? _session.Capture(loadingToken, requireSignedIn: true);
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
                if (suppliedLease is null)
                    lease.Dispose();
            }
        }, token);

        private async Task ToggleLikeAsync(TrackViewModel row) => await RunWrite(async lease =>
        {
            var liked = await _store.ToggleLikeAsync(lease, row.Track);
            lease.ThrowIfStale();
            _projection.SetLikeState(row.Id, liked);
        }, CancellationToken.None, suppliedLease: null);

        private void OnSnapshotChanged(LibrarySnapshot snapshot)
        {
            if (!_store.IsCurrentSnapshot(snapshot))
                return;

            _dispatcher.Post(() =>
            {
                if (_store.IsCurrentSnapshot(snapshot))
                    ApplySnapshot(snapshot);
            });
        }

        private void ApplySnapshot(LibrarySnapshot snapshot)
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
            LibraryProjection.Reconcile(MyTracks, _projection.ProjectTracks(MyTracks, snapshot.OwnedTracks, snapshot));
            LibraryProjection.Reconcile(
                FavoriteTracks,
                _projection.ProjectTracks(FavoriteTracks, snapshot.FavoriteTracks, snapshot));
            LibraryProjection.Reconcile(
                Playlists,
                snapshot.Playlists.Select(summary => _projection.ProjectPlaylist(Playlists, summary)).ToArray());
            LibraryProjection.Reconcile(
                Albums,
                snapshot.Albums.Select(album => _projection.ProjectAlbum(Albums, album)).ToArray());
            LibraryProjection.Reconcile(Collections, Playlists.Concat(Albums).ToArray());

            OnPropertyChanged(nameof(HasFavoriteTracks));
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

        private async Task<IReadOnlyList<Track>> LoadMixTracksAsync(Guid id, CancellationToken token)
        {
            var mix = await _api!.Listening.GetMixAsync(id, token);

            return await Task.WhenAll(mix.Items.Select(item => _api.Tracks.GetTrackAsync(item.TrackId, token)));
        }

        private async Task LoadCollectionTracksAsync(CollectionViewModel? collection, SessionLease lease)
        {
            if (collection is null || _api is null)
                return;

            lease.ThrowIfStale();

            IReadOnlyList<Track> loaded = collection.Playlist is { } playlist
                ? await FetchPages(page => _api.Playlists.GetPlaylistTracksAsync(playlist.Id, page, 50, lease.Token))
                : collection.Album is { } album
                    ? await FetchPages(page => _api.Albums.GetAlbumTracksAsync(album.Id, page, 50, lease.Token))
                    : collection.Mix is { } mix
                        ? await LoadMixTracksAsync(mix.Id, lease.Token)
                        : [];

            lease.ThrowIfStale();
            LibraryProjection.Reconcile(collection.Tracks, _projection.ProjectTracks(collection.Tracks, loaded, _snapshot));
        }

        private async Task OpenCollectionAsync(CollectionViewModel? collection, SessionLease lease)
        {
            if (collection is null)
                return;

            lease.ThrowIfStale();
            SelectedCollection = collection;
            _navigation.Navigate(NativeRoute.Collection, recordHistory: true);
            _clearError();

            await LoadCollectionTracksAsync(collection, lease);
        }

        private void FinishPlaylistEdit()
        {
            Editor.FinishPlaylistEdit();
        }

        private bool IsCurrentLibrary(SessionLease lease)
        {
            var snapshot = _store.Snapshot;
            return _store.IsCurrentSnapshot(snapshot)
                && snapshot.AccountId == lease.UserId
                && snapshot.SessionGeneration == lease.Generation;
        }

        private bool HasPlaylist(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease) && _store.Snapshot.Playlists.Any(item => item.Playlist.Id == id);

        private bool HasAlbum(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease) && _store.Snapshot.Albums.Any(item => item.Id == id);

        private bool HasOwnedTrack(SessionLease lease, Guid id) =>
            IsCurrentLibrary(lease)
            && _store.Snapshot.OwnedTracks.Any(item => item.Id == id && item.OwnerUserId == lease.UserId);

        private static string FormatDuration(IEnumerable<TrackViewModel> tracks)
        {
            var seconds = (int)tracks.Sum(t => Math.Max(0, t.Track.Duration));
            return $"{seconds / 60} min {seconds % 60:00} s";
        }

        private static async Task<IReadOnlyList<T>> FetchPages<T>(Func<int, Task<Page<T>>> fetch)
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

        private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
        {
            target.Clear();
            foreach (var item in items)
                target.Add(item);
        }
    }
}
