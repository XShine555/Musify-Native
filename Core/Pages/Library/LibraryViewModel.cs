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
        ITrackViewModelFactory, ICollectionViewModelFactory, ILibraryEditorHost,
        ILibraryEditTarget
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly LibraryStore _store;

        readonly IUiDispatcher _dispatcher;

        readonly TimeProvider _time;

        readonly INavigationService _navigation;

        readonly ILibraryPlayBack _playBack;

        readonly IErrorReporter _errors;

        readonly ILoadingScope _loading;

        readonly ITrackLikes _likes;

        readonly PlayBackSources _sources;

        readonly LibraryProjection _projection;

        readonly CollectionTracksLoader _collectionTracks;

        readonly TrackRowRegistry _rows;

        readonly List<IPartialTrackList> _partialLists = [];

        int _trackPlayRequest;

        LibrarySnapshot _snapshot;

        CollectionViewModel? _selectedCollection;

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
            _collectionTracks = new CollectionTracksLoader(api, store, _projection);

            Edits = new LibraryEdits(
                api,
                session,
                store,
                tracks,
                playlists,
                albums,
                navigation,
                errors,
                loading,
                this);

            var playlistEditor = new PlaylistEditorViewModel(this, new CoAuthorEditorViewModel(api, session, time, errors));
            var albumEditor = new AlbumEditorViewModel(this);
            var trackEditor = new TrackEditorViewModel(
                this,
                navigation,
                new CoAuthorEditorViewModel(api, session, time, errors));
            Editor = new LibraryEditorViewModel(navigation, this, session, playlistEditor, albumEditor, trackEditor);

            sources.Register(PlayBackSourceKind.Favorites, FavoriteTracks);
            sources.Register(PlayBackSourceKind.List, MyTracks);
            AddTrackToSelectedPlaylistCommand = new AsyncRelayCommand<TrackViewModel>(
                (item, cancellationToken) => SelectedCollection?.Playlist != null && item != null
                    ? Edits.AddTrackToPlaylistAsync(SelectedCollection.Playlist.Id, item.Id, cancellationToken)
                    : Task.CompletedTask,
                _ => CanManageSelectedCollection);
            RemoveTrackFromSelectedPlaylistCommand = new AsyncRelayCommand<TrackViewModel>(
                (item, cancellationToken) => SelectedCollection?.Playlist != null && item != null
                    ? Edits.RemoveTrackFromPlaylistAsync(SelectedCollection.Playlist.Id, item.Id, cancellationToken)
                    : Task.CompletedTask,
                _ => CanManageSelectedCollection);

            ContentLoad.PropertyChanged += (_, _) => NotifyEmptyStates();
            store.SnapshotChanged += OnSnapshotChanged;
            loading.LoadingChanged += NotifyApplicationLoadingChanged;
            ApplySnapshot(_snapshot);
        }

        public event Action? PlaylistsChanged;

        public event Action? FavoritesChanged;

        public event Action<CollectionViewModel>? CollectionTracksChanged
        {
            add => _collectionTracks.TracksChanged += value;
            remove => _collectionTracks.TracksChanged -= value;
        }

        internal event Action? OwnedTracksChanged;

        public LibraryEditorViewModel Editor { get; }

        public LibraryEdits Edits { get; }

        public PendingLoad ContentLoad { get; } = new PendingLoad();

        public BatchedObservableCollection<TrackViewModel> FavoriteTracks { get; } = [];

        public BatchedObservableCollection<TrackViewModel> MyTracks { get; } = [];

        public ObservableCollection<CollectionViewModel> Collections { get; } = [];

        public ObservableCollection<CollectionViewModel> Playlists { get; } = [];

        public ObservableCollection<CollectionViewModel> Albums { get; } = [];

        public BatchedObservableCollection<AvailableGenre> AvailableGenres { get; } = [];

        public bool HasFavoriteTracks => FavoriteTracks.Count > 0;

        public bool HasPlaylists => Playlists.Count > 0;

        public bool HasAlbums => Albums.Count > 0;

        public bool ShowsEmptyFavorites => !HasFavoriteTracks && !ContentLoad.IsPending;

        public bool ShowsEmptyPlaylists => !HasPlaylists && !ContentLoad.IsPending;

        public bool IsContentLoaded => _store.Snapshot.IsLoaded;

        public string? CurrentAccountId => _session.AccountId;

        public string AccountName => _session.AccountName;

        public bool IsLoading => _loading.IsLoading;

        public CollectionViewModel? SelectedCollection
        {
            get => _selectedCollection;
            private set
            {
                if (!SetProperty(ref _selectedCollection, value))
                    return;

                _sources.ShowCollection(value);
                NotifyPlaylistPermissionsChanged();
            }
        }

        public bool CanManageSelectedCollection => CanEditPlaylist(SelectedCollection?.Playlist);

        public bool CanDeleteSelectedPlaylist => CanDeletePlaylist(SelectedCollection?.Playlist);

        public bool CanLeaveSelectedPlaylist => CanLeavePlaylist(SelectedCollection?.Playlist);

        public bool ShowsPlaylistLinks => _session.CurrentUser != null && HasPlaylists;

        public AsyncRelayCommand<TrackViewModel> AddTrackToSelectedPlaylistCommand { get; }

        public AsyncRelayCommand<TrackViewModel> RemoveTrackFromSelectedPlaylistCommand { get; }

        public TrackViewModel CreateTrack(Track track) =>
            _projection.CreateTrack(_snapshot, track);

        public CollectionViewModel CreateAlbum(Album album) => _projection.CreateAlbum(album);

        public CollectionViewModel CreatePlaylist(Playlist playlist, int? count) =>
            _projection.CreatePlaylist(playlist, count);

        public async Task PlayAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            var request = Interlocked.Increment(ref _trackPlayRequest);
            var generation = _session.Generation;

            var collection = SelectedCollection;
            if (!_playBack.HasRemoteQueue
                && _collectionTracks.IsPartial
                && collection != null
                && collection.Tracks.Contains(track))
            {
                await _collectionTracks.WaitForAllTracksAsync(cancellationToken);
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
            var context = _playBack.UsesRemoteQueue ? collection.ToPlayBackContext() : null;
            if (context != null)
            {
                await _playBack.StartRemotePlayBackAsync(context, new BeginningPlayBackStart(), cancellationToken);
                return;
            }

            await OpenAsync(collection, cancellationToken);
            await _playBack.PlayTracksAsync(collection.Tracks.ToList(), cancellationToken);
        }

        public Task SelectQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            _playBack.SelectRemoteQueueEntryAsync(queueEntryId, cancellationToken);

        public Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            _likes.ToggleAsync(track, cancellationToken);

        public void RecordFailure(Exception exception, string operation) => _errors.Record(exception, operation);

        public void RegisterPartialList(IPartialTrackList list) => _partialLists.Add(list);

        public void SelectCollection(CollectionViewModel? collection) => SelectedCollection = collection;

        public void ResetAlbumCreation() => Edits.ResetAlbumCreation();

        bool ShouldQueueAllOwnedTracks(TrackViewModel track) =>
            _session.CurrentUser != null
            && !_playBack.HasRemoteQueue
            && _partialLists.Any(list => list.IsPartial && list.Contains(track));

        public bool CanEditPlaylist(CollectionViewModel collection) => CanEditPlaylist(collection.Playlist);

        public void ApplyCurrentSnapshot() => ApplySnapshot(_store.Snapshot);

        void NotifyApplicationLoadingChanged()
        {
            OnPropertyChanged(nameof(IsLoading));
            Editor.NotifyApplicationLoadingChanged();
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

        public bool TryRestoreCollection(CollectionViewModel collection)
        {
            var target = new CollectionTarget(collection);
            if (SelectedCollection != null && new CollectionTarget(SelectedCollection) == target)
                return false;

            SelectedCollection = Collections.FirstOrDefault(item => new CollectionTarget(item) == target) ?? collection;

            return true;
        }

        public Task ReloadSelectedCollectionAsync(CancellationToken cancellationToken)
        {
            var collection = SelectedCollection;
            if (collection == null)
                return Task.CompletedTask;

            return _loading.RunAsync(async token =>
            {
                using var lease = _session.Capture(AuthRequirement.Optional, token);
                await _collectionTracks.LoadAsync(collection, lease);
            }, cancellationToken);
        }

        public async Task RefreshSelectedPlaylistAsync(Guid playlistId, SessionLease lease)
        {
            if (SelectedCollection == null || SelectedCollection.Playlist?.Id != playlistId)
                return;

            var collection = Playlists.FirstOrDefault(item => item.Playlist?.Id == playlistId) ?? SelectedCollection;
            await _collectionTracks.LoadAsync(collection, lease);
            if (SelectedCollection?.Playlist?.Id == playlistId)
                SelectedCollection = collection;
        }

        public Task LoadAllOwnedTracksAsync(CancellationToken cancellationToken) =>
            _loading.RunAsync(async token =>
            {
                using var lease = _session.Capture(AuthRequirement.Required, token);
                await _store.LoadAllOwnedTracksAsync(lease);
            }, cancellationToken);

        public SearchDebouncer CreateSearchDebouncer(TimeSpan delay, Action refresh) =>
            new SearchDebouncer(_time, _dispatcher, delay, refresh);

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _store.SnapshotChanged -= OnSnapshotChanged;
            _loading.LoadingChanged -= NotifyApplicationLoadingChanged;
        }

        public bool CanDeletePlaylist(Playlist? playlist) =>
            CanEditPlaylist(playlist) && playlist?.Role != ResourceRole.CoAuthor;

        public bool CanLeavePlaylist(Playlist? playlist) =>
            CanEditPlaylist(playlist) && playlist?.Role == ResourceRole.CoAuthor;

        internal bool CanEditPlaylist(Playlist? playlist) =>
            _session.CurrentUser != null
            && playlist != null
            && Playlists.Any(item => item.Playlist?.Id == playlist.Id && item.Playlist.Role != ResourceRole.None);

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
                Edits.ClearActionMessages();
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

        public async Task OpenCollectionAsync(CollectionViewModel? collection, SessionLease lease)
        {
            if (collection == null)
                return;

            lease.ThrowIfStale();
            SelectedCollection = collection;
            _navigation.Navigate(new CollectionTarget(collection), recordHistory: true);
            _errors.Clear();

            await _collectionTracks.LoadAsync(collection, lease);
        }
    }
}
