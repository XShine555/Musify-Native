using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.State.Library
{
    public sealed class LibraryStore : IDisposable
    {
        readonly Lock _sync = new Lock();

        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly LibraryPageLoader _pageLoader;

        readonly LibraryRefreshVersions _refreshVersions = new LibraryRefreshVersions();

        readonly FavoriteTrackOverrides _favoriteOverrides = new FavoriteTrackOverrides();

        readonly ILogger<LibraryStore> _logger;

        LibrarySnapshot _snapshot;

        long _revision;

        bool _disposed;

        public LibraryStore(IMusifyApi api, SessionState session, ILogger<LibraryStore> logger)
        {
            _api = api;
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _logger = logger;
            _pageLoader = new LibraryPageLoader(api);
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
            if (lease.UserId == null)
            {
                PublishForLease(lease, isLoaded: true);
                return null;
            }

            var request = BeginRefresh(_refreshVersions.BeginFull);

            var result = await _pageLoader.LoadLibraryAsync(lease);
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
            if (lease.UserId == null)
            {
                PublishForLease(lease, isLoaded: true);
                return new LibraryPlaylistRefreshResult(true, null);
            }

            var request = BeginRefresh(_refreshVersions.BeginPlaylists);

            var result = await _pageLoader.LoadPlaylistsAsync(lease);
            lease.ThrowIfStale();

            if (result.Playlists == null)
                return new LibraryPlaylistRefreshResult(
                    false,
                    IsCurrentRequest(request.Playlists, LibraryRefreshSection.Playlists) ? result.Error : null);

            if (!TryCommitRefresh(lease, request, null, null, result.Playlists, null, null))
            {
                lease.ThrowIfStale();
                return new LibraryPlaylistRefreshResult(true, null);
            }

            return new LibraryPlaylistRefreshResult(result.PlaylistEndpointSucceeded, result.Error);
        }

        internal async Task LoadAllOwnedTracksAsync(SessionLease lease)
        {
            EnsureLease(lease);
            var userId = lease.UserId ?? throw new InvalidOperationException("Sign in to load tracks for the album.");
            var request = BeginRefresh(_refreshVersions.BeginOwnedTracks);
            var tracks = await _pageLoader.FetchAllPagesAsync(
                lease,
                (page, size, token) => _api.Tracks.GetUserTracksAsync(userId, page, size, token));
            lease.ThrowIfStale();

            TryCommitRefresh(lease, request, tracks.Where(track => track.OwnerUserId == userId), null, null, null, null);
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
                var summary = new PlaylistSummary(playlist, playlist.TrackCount ?? existing?.TrackCount);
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
            if (string.IsNullOrWhiteSpace(lease.UserId))
                throw new InvalidOperationException("Sign in to use this feature.");

            var isLiked = await _api.Listening.ToggleLikeAsync(track.Id, lease.Token);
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

        bool TryCommitRefresh(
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
                var nextFavorites = ownsFavorites && favoriteTracks != null
                    ? _favoriteOverrides.Merge(favoriteTracks)
                    : current.FavoriteTracks;
                next = CreateSnapshot(
                    lease.UserId,
                    lease.Generation,
                    true,
                    ownsTracks && ownedTracks != null ? ownedTracks : current.OwnedTracks,
                    nextFavorites,
                    ownsPlaylists && playlistError == null && playlists != null ? playlists : current.Playlists,
                    ownsAlbums && albums != null ? albums : current.Albums);
                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);

            return true;
        }

        LibraryRefreshRequest BeginRefresh(Func<LibraryRefreshRequest> begin)
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                return begin();
            }
        }

        bool IsCurrentRequest(long request, LibraryRefreshSection section)
        {
            lock (_sync)
                return _refreshVersions.IsCurrent(request, section);
        }

        void PublishForLease(SessionLease lease, bool isLoaded)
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

        LibrarySnapshot SnapshotForAccount(string? accountId, long generation)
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

        void OnSessionChanged(SessionChange change)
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

        bool IsCurrentChange(SessionChange change) =>
            change.Generation == _session.Generation
            && string.Equals(change.AccountId, _session.AccountId, StringComparison.Ordinal);

        void EnsureLease(SessionLease lease)
        {
            ArgumentNullException.ThrowIfNull(lease);
            if (!ReferenceEquals(lease.Owner, _session))
                throw new InvalidOperationException("The session lease belongs to a different SessionState.");
            lock (_sync)
                ObjectDisposedException.ThrowIf(_disposed, this);
            lease.ThrowIfStale();
        }

        LibrarySnapshot CreateSnapshot(
            string? accountId,
            long generation,
            bool isLoaded,
            IEnumerable<Track> ownedTracks,
            IEnumerable<Track> favoriteTracks,
            IEnumerable<PlaylistSummary> playlists,
            IEnumerable<Album> albums) =>
            new LibrarySnapshot(checked(++_revision), accountId, generation, isLoaded, ownedTracks, favoriteTracks, playlists, albums);

        void RaiseSnapshotChangedIfCurrent(LibrarySnapshot snapshot)
        {
            if (!IsCurrentSnapshot(snapshot))
                return;

            var handlers = SnapshotChanged;
            if (handlers == null)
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
                    _logger.LogError(exception, "A library snapshot observer failed.");
                }
            }
        }
    }
}
