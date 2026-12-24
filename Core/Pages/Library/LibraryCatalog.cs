using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class LibraryCatalog : ObservableObject, IDisposable
    {
        readonly LibraryStore _store;

        readonly TrackRowFactory _trackRows;

        readonly CollectionRowFactory _collectionRows;

        readonly TrackRowRegistry _rows;

        readonly CollectionBrowser _browser;

        readonly SessionState _session;

        readonly ILoadingScope _loading;

        readonly IUiDispatcher _dispatcher;

        string? _accountId;

        bool _isDisposed;

        public LibraryCatalog(
            LibraryStore store,
            TrackRowFactory trackRows,
            CollectionRowFactory collectionRows,
            TrackRowRegistry rows,
            CollectionBrowser browser,
            PlayBackSources sources,
            SessionState session,
            ILoadingScope loading,
            IUiDispatcher dispatcher)
        {
            _store = store;
            _trackRows = trackRows;
            _collectionRows = collectionRows;
            _rows = rows;
            _browser = browser;
            _session = session;
            _loading = loading;
            _dispatcher = dispatcher;
            _accountId = store.Snapshot.AccountId;

            sources.Register(PlayBackSourceKind.Favorites, FavoriteTracks);
            sources.Register(PlayBackSourceKind.List, MyTracks);
            store.SnapshotChanged += OnSnapshotChanged;
            ApplyCurrentSnapshot();
        }

        public event Action? AccountSwitched;

        public event Action? SessionChanged;

        public event Action? OwnedTracksChanged;

        public event Action? FavoritesChanged;

        public event Action? PlaylistsChanged;

        public event Action? Updated;

        public PendingLoad ContentLoad { get; } = new PendingLoad();

        public BatchedObservableCollection<TrackViewModel> FavoriteTracks { get; } = [];

        public BatchedObservableCollection<TrackViewModel> MyTracks { get; } = [];

        public ObservableCollection<CollectionViewModel> Playlists { get; } = [];

        public ObservableCollection<CollectionViewModel> Albums { get; } = [];

        public bool HasFavoriteTracks => FavoriteTracks.Count > 0;

        public bool HasPlaylists => Playlists.Count > 0;

        public bool HasAlbums => Albums.Count > 0;

        public bool IsContentLoaded => _store.Snapshot.IsLoaded;

        public CollectionViewModel? FindPlaylist(Guid id) => Playlists.FirstOrDefault(item => item.Playlist?.Id == id);

        public CollectionViewModel? FindAlbum(Guid id) => Albums.FirstOrDefault(item => item.Album?.Id == id);

        public void NotifySessionChanged() => SessionChanged?.Invoke();

        public async Task<Exception?> RefreshAsync(SessionLease lease)
        {
            using var pending = ContentLoad.Begin(hasContent: IsContentLoaded);
            var error = await _store.RefreshAsync(lease);
            lease.ThrowIfStale();
            ApplyCurrentSnapshot();

            return error;
        }

        public Task LoadAllOwnedTracksAsync(CancellationToken cancellationToken) =>
            _loading.RunAsync(async token =>
            {
                using var lease = _session.Capture(AuthRequirement.Required, token);
                await _store.LoadAllOwnedTracksAsync(lease);
            }, cancellationToken);

        public void ApplyCurrentSnapshot() => ApplySnapshot(_store.Snapshot);

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _store.SnapshotChanged -= OnSnapshotChanged;
        }

        void OnSnapshotChanged(LibrarySnapshot snapshot)
        {
            if (!_store.IsCurrentSnapshot(snapshot))
                return;

            _dispatcher.Post(() => ApplySnapshot(snapshot));
        }

        void ApplySnapshot(LibrarySnapshot snapshot)
        {
            if (!_store.IsCurrentSnapshot(snapshot))
                return;

            if (_accountId != snapshot.AccountId)
            {
                _accountId = snapshot.AccountId;
                _browser.Select(null);
                AccountSwitched?.Invoke();
            }

            var hadPlaylists = HasPlaylists;
            var hadAlbums = HasAlbums;
            var previousPlaylists = Playlists.ToArray();

            _rows.ApplyLikeState(snapshot);
            MyTracks.Reconcile(_trackRows.ProjectTracks(MyTracks, snapshot.OwnedTracks, snapshot));
            FavoriteTracks.Reconcile(_trackRows.ProjectTracks(FavoriteTracks, snapshot.FavoriteTracks, snapshot));
            Playlists.Reconcile(_collectionRows.ProjectPlaylists(Playlists, snapshot.Playlists));
            Albums.Reconcile(_collectionRows.ProjectAlbums(Albums, snapshot.Albums));
            OwnedTracksChanged?.Invoke();
            FavoritesChanged?.Invoke();

            OnPropertyChanged(nameof(HasFavoriteTracks));
            if (hadPlaylists != HasPlaylists)
                OnPropertyChanged(nameof(HasPlaylists));

            if (hadAlbums != HasAlbums)
                OnPropertyChanged(nameof(HasAlbums));

            if (!previousPlaylists.SequenceEqual(Playlists, ReferenceEqualityComparer.Instance))
                PlaylistsChanged?.Invoke();

            Updated?.Invoke();
        }
    }
}
