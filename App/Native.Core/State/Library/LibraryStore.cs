using System.Diagnostics;
using Native.Core.Api;
using Native.Core.Models.Albums;
using Native.Core.Models.Playlists;
using Native.Core.Models.Tracks;
using Native.Core.State.Session;

namespace Native.Core.State.Library
{
    public sealed class LibraryStore : IDisposable
    {
        private readonly object _sync = new();

        private readonly MusifyApiClient? _api;

        private readonly SessionState _session;

        private readonly LibraryPageLoader? _pageLoader;

        private readonly LibraryRefreshVersions _refreshVersions = new();

        private readonly FavoriteTrackOverrides _favoriteOverrides = new();

        private LibrarySnapshot _snapshot;

        private long _revision;

        private bool _disposed;

        public LibraryStore(MusifyApiClient? api, SessionState session)
        {
            _api = api;
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _pageLoader = api is null ? null : new LibraryPageLoader(api);
            _snapshot = CreateSnapshot(_session.AccountId, _session.Generation, false, [], [], [], []);
            _session.Changed += OnSessionChanged;
        }

        public LibrarySnapshot Snapshot
        {
            get
            {
                lock (_sync)
                    return _snapshot;
            }
        }

        public event Action<LibrarySnapshot>? SnapshotChanged;

        public bool IsCurrentSnapshot(LibrarySnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            lock (_sync)
            {
                return !_disposed
                    && ReferenceEquals(_snapshot, snapshot)
                    && snapshot.Revision == _revision
                    && snapshot.SessionGeneration == _session.Generation
                    && string.Equals(snapshot.AccountId, _session.AccountId, StringComparison.Ordinal);
            }
        }

        public async Task<Exception?> RefreshAsync(SessionLease lease)
        {
            EnsureLease(lease);
            if (lease.UserId is null || _api is null)
            {
                PublishForLease(lease, isLoaded: true);
                return null;
            }

            var request = BeginRefresh(_refreshVersions.BeginFull);

            var result = await _pageLoader!.LoadLibraryAsync(lease).ConfigureAwait(false);
            lease.ThrowIfStale();

            if (!TryCommitRefresh(
                lease,
                request,
                result.OwnedTracks,
                result.FavoriteTracks,
                result.Playlists,
                result.PlaylistEndpointError,
                result.Albums))
            {
                lease.ThrowIfStale();
                return null;
            }

            return result.ToException(
                IsCurrentRequest(request.Favorites, LibraryRefreshSection.Favorites),
                IsCurrentRequest(request.OwnedTracks, LibraryRefreshSection.OwnedTracks),
                IsCurrentRequest(request.Playlists, LibraryRefreshSection.Playlists),
                IsCurrentRequest(request.Albums, LibraryRefreshSection.Albums));
        }

        public async Task<LibraryPlaylistRefreshResult> RefreshPlaylistsAsync(SessionLease lease)
        {
            EnsureLease(lease);
            if (lease.UserId is null || _api is null)
            {
                PublishForLease(lease, isLoaded: true);
                return new(true, null);
            }

            var request = BeginRefresh(_refreshVersions.BeginPlaylists);

            var result = await _pageLoader!.LoadPlaylistsAsync(lease).ConfigureAwait(false);
            lease.ThrowIfStale();

            if (result.Playlists is null)
                return new(
                    false,
                    IsCurrentRequest(request.Playlists, LibraryRefreshSection.Playlists) ? result.Error : null);

            if (!TryCommitRefresh(lease, request, null, null, result.Playlists, null, null))
            {
                lease.ThrowIfStale();
                return new(true, null);
            }

            return new(result.PlaylistEndpointSucceeded, result.Error);
        }

        internal void UpsertPlaylistUnderLease(SessionLease lease, Playlist playlist)
        {
            ArgumentNullException.ThrowIfNull(playlist);
            EnsureLease(lease);
            LibrarySnapshot next;
            lock (_sync)
            {
                EnsureLease(lease);
                _refreshVersions.InvalidatePlaylists();

                var current = SnapshotForAccount(lease.UserId, lease.Generation);
                var existingIndex = current.Playlists.ToList().FindIndex(item => item.Playlist.Id == playlist.Id);
                var existing = existingIndex >= 0 ? current.Playlists[existingIndex] : null;
                var summary = new PlaylistSummary(playlist, existing?.TrackCount);
                var playlists = current.Playlists.ToList();
                if (existingIndex >= 0)
                    playlists[existingIndex] = summary;
                else
                    playlists.Add(summary);

                next = CreateSnapshot(
                    lease.UserId,
                    lease.Generation,
                    current.IsLoaded,
                    current.OwnedTracks,
                    current.FavoriteTracks,
                    playlists,
                    current.Albums);
                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);
        }

        public async Task<bool> ToggleLikeAsync(SessionLease lease, Track track)
        {
            ArgumentNullException.ThrowIfNull(track);
            EnsureLease(lease);
            if (_api is null)
                throw new InvalidOperationException("Musify service configuration is missing.");
            if (string.IsNullOrWhiteSpace(lease.UserId))
                throw new InvalidOperationException("Sign in to use this feature.");

            var isLiked = await _api!.Listening.ToggleLikeAsync(track.Id, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            LibrarySnapshot next;
            lock (_sync)
            {
                EnsureLease(lease);
                _favoriteOverrides.Apply(track, isLiked);

                var current = SnapshotForAccount(lease.UserId, lease.Generation);
                var favorites = current.FavoriteTracks.ToList();
                if (isLiked)
                {
                    if (favorites.All(item => item.Id != track.Id))
                        favorites.Add(LibrarySnapshot.CloneTrack(track));
                }
                else
                {
                    favorites.RemoveAll(item => item.Id == track.Id);
                }

                next = CreateSnapshot(
                    lease.UserId,
                    lease.Generation,
                    current.IsLoaded,
                    current.OwnedTracks,
                    favorites,
                    current.Playlists,
                    current.Albums);
                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);

            return isLiked;
        }

        internal void UpdateOwnedTracksUnderLease(SessionLease lease, IEnumerable<Track> tracks)
        {
            ArgumentNullException.ThrowIfNull(tracks);
            EnsureLease(lease);
            var ownedTracks = tracks.Where(track => track.OwnerUserId == lease.UserId).ToArray();
            LibrarySnapshot next;
            lock (_sync)
            {
                EnsureLease(lease);
                _refreshVersions.InvalidateOwnedTracks();

                var current = SnapshotForAccount(lease.UserId, lease.Generation);
                next = CreateSnapshot(
                    lease.UserId,
                    lease.Generation,
                    true,
                    ownedTracks,
                    current.FavoriteTracks,
                    current.Playlists,
                    current.Albums);
                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                    return;

                _disposed = true;
                _refreshVersions.InvalidateAll();
                _favoriteOverrides.Clear();
            }

            _session.Changed -= OnSessionChanged;
            SnapshotChanged = null;
        }

        private bool TryCommitRefresh(
            SessionLease lease,
            LibraryRefreshRequest request,
            IEnumerable<Track>? ownedTracks,
            IEnumerable<Track>? favoriteTracks,
            IEnumerable<PlaylistSummary>? playlists,
            Exception? playlistError,
            IEnumerable<Album>? albums)
        {
            LibrarySnapshot next;
            lock (_sync)
            {
                EnsureLease(lease);
                var ownsTracks = _refreshVersions.IsCurrent(request.OwnedTracks, LibraryRefreshSection.OwnedTracks);
                var ownsFavorites = _refreshVersions.IsCurrent(request.Favorites, LibraryRefreshSection.Favorites);
                var ownsPlaylists = _refreshVersions.IsCurrent(request.Playlists, LibraryRefreshSection.Playlists);
                var ownsAlbums = _refreshVersions.IsCurrent(request.Albums, LibraryRefreshSection.Albums);
                if (!ownsTracks && !ownsFavorites && !ownsPlaylists && !ownsAlbums)
                    return false;

                var current = SnapshotForAccount(lease.UserId, lease.Generation);
                var nextFavorites = ownsFavorites && favoriteTracks is not null
                    ? _favoriteOverrides.Merge(favoriteTracks)
                    : current.FavoriteTracks;
                next = CreateSnapshot(
                    lease.UserId,
                    lease.Generation,
                    true,
                    ownsTracks && ownedTracks is not null ? ownedTracks : current.OwnedTracks,
                    nextFavorites,
                    ownsPlaylists && playlistError is null && playlists is not null ? playlists : current.Playlists,
                    ownsAlbums && albums is not null ? albums : current.Albums);
                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);

            return true;
        }

        private LibraryRefreshRequest BeginRefresh(Func<LibraryRefreshRequest> begin)
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                return begin();
            }
        }

        private bool IsCurrentRequest(long request, LibraryRefreshSection section)
        {
            lock (_sync)
                return _refreshVersions.IsCurrent(request, section);
        }

        private void PublishForLease(SessionLease lease, bool isLoaded)
        {
            LibrarySnapshot next;
            lock (_sync)
            {
                EnsureLease(lease);
                var current = SnapshotForAccount(lease.UserId, lease.Generation);
                next = CreateSnapshot(
                    lease.UserId,
                    lease.Generation,
                    isLoaded,
                    current.OwnedTracks,
                    current.FavoriteTracks,
                    current.Playlists,
                    current.Albums);
                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);
        }

        private LibrarySnapshot SnapshotForAccount(string? accountId, long generation)
        {
            if (string.Equals(_snapshot.AccountId, accountId, StringComparison.Ordinal))
            {
                return _snapshot.SessionGeneration == generation
                    ? _snapshot
                    : CreateSnapshot(
                        accountId,
                        generation,
                        _snapshot.IsLoaded,
                        _snapshot.OwnedTracks,
                        _snapshot.FavoriteTracks,
                        _snapshot.Playlists,
                        _snapshot.Albums);
            }

            return CreateSnapshot(accountId, generation, false, [], [], [], []);
        }

        private void OnSessionChanged(SessionChange change)
        {
            if (!IsCurrentChange(change))
                return;

            LibrarySnapshot next;
            lock (_sync)
            {
                if (_disposed || !IsCurrentChange(change))
                    return;

                _refreshVersions.InvalidateAll();
                if (change.IdentityChanged)
                    _favoriteOverrides.Clear();

                var current = _snapshot;
                var sameAccount = !change.IdentityChanged
                    && string.Equals(current.AccountId, change.AccountId, StringComparison.Ordinal);
                next = sameAccount
                    ? CreateSnapshot(
                        change.AccountId,
                        change.Generation,
                        current.IsLoaded,
                        current.OwnedTracks,
                        current.FavoriteTracks,
                        current.Playlists,
                        current.Albums)
                    : CreateSnapshot(change.AccountId, change.Generation, false, [], [], [], []);
                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);
        }

        private bool IsCurrentChange(SessionChange change) =>
            change.Generation == _session.Generation
            && string.Equals(change.AccountId, _session.AccountId, StringComparison.Ordinal);

        private void EnsureLease(SessionLease lease)
        {
            ArgumentNullException.ThrowIfNull(lease);
            if (!ReferenceEquals(lease.Owner, _session))
                throw new InvalidOperationException("The session lease belongs to a different SessionState.");
            lock (_sync)
                ObjectDisposedException.ThrowIf(_disposed, this);
            lease.ThrowIfStale();
        }

        private LibrarySnapshot CreateSnapshot(
            string? accountId,
            long generation,
            bool isLoaded,
            IEnumerable<Track> ownedTracks,
            IEnumerable<Track> favoriteTracks,
            IEnumerable<PlaylistSummary> playlists,
            IEnumerable<Album> albums) =>
            new(checked(++_revision), accountId, generation, isLoaded, ownedTracks, favoriteTracks, playlists, albums);

        private void RaiseSnapshotChangedIfCurrent(LibrarySnapshot snapshot)
        {
            if (!IsCurrentSnapshot(snapshot))
                return;

            var handlers = SnapshotChanged;
            if (handlers is null)
                return;

            foreach (Action<LibrarySnapshot> handler in handlers.GetInvocationList())
            {
                try
                {
                    if (IsCurrentSnapshot(snapshot))
                        handler(snapshot);
                }
                catch (Exception exception)
                {
                    Trace.TraceError("A library snapshot observer failed: {0}", exception.GetType().Name);
                }
            }
        }
    }
}
