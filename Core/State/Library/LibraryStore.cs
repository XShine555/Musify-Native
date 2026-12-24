using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Session;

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

        bool _disposed;

        public LibraryStore(IMusifyApi api, SessionState session, ILogger<LibraryStore> logger)
        {
            _api = api;
            _session = session;
            _logger = logger;
            _pageLoader = new LibraryPageLoader(api);
            _snapshot = new LibrarySnapshot(session.AccountId, session.Generation);
            _session.Changed += OnSessionChanged;
        }

        public event Action<LibrarySnapshot>? SnapshotChanged;

        public LibrarySnapshot Snapshot
        {
            get
            {
                lock (_sync)
                    return _snapshot;
            }
        }

        public bool IsCurrentSnapshot(LibrarySnapshot snapshot)
        {
            lock (_sync)
            {
                return !_disposed
                    && ReferenceEquals(_snapshot, snapshot)
                    && snapshot.SessionGeneration == _session.Generation
                    && string.Equals(snapshot.AccountId, _session.AccountId, StringComparison.Ordinal);
            }
        }

        public bool IsCurrentFor(SessionLease lease)
        {
            var snapshot = Snapshot;

            return IsCurrentSnapshot(snapshot)
                && snapshot.SessionGeneration == lease.Generation
                && snapshot.AccountId == lease.UserId;
        }

        public async Task<Exception?> RefreshAsync(SessionLease lease)
        {
            EnsureLease(lease);
            if (lease.UserId == null)
            {
                Commit(lease, current => current with { IsLoaded = true });
                return null;
            }

            var request = BeginRefresh(_refreshVersions.BeginFull);
            var result = await _pageLoader.LoadLibraryAsync(lease);
            lease.ThrowIfStale();

            var sections = new LibrarySections
            {
                OwnedTracks = result.OwnedTracks,
                FavoriteTracks = result.FavoriteTracks,
                Playlists = result.Playlists,
                Albums = result.Albums
            };
            if (!TryCommitRefresh(lease, request, sections))
                return null;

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
                Commit(lease, current => current with { IsLoaded = true });
                return new LibraryPlaylistRefreshResult(true, null);
            }

            var request = BeginRefresh(_refreshVersions.BeginPlaylists);
            var result = await _pageLoader.LoadPlaylistsAsync(lease);
            lease.ThrowIfStale();

            if (result.Playlists == null)
                return new LibraryPlaylistRefreshResult(
                    false,
                    IsCurrentRequest(request.Playlists, LibraryRefreshSection.Playlists) ? result.Error : null);

            if (!TryCommitRefresh(lease, request, new LibrarySections { Playlists = result.Playlists }))
                return new LibraryPlaylistRefreshResult(true, null);

            return new LibraryPlaylistRefreshResult(result.PlaylistEndpointSucceeded, result.Error);
        }

        public async Task<bool> ToggleLikeAsync(SessionLease lease, Track track)
        {
            EnsureLease(lease);
            if (string.IsNullOrWhiteSpace(lease.UserId))
                throw new SignInRequiredException();

            var isLiked = await _api.Listening.ToggleLikeAsync(track.Id, lease.Token);
            lease.ThrowIfStale();

            Commit(lease, current =>
            {
                _favoriteOverrides.Apply(track, isLiked);

                return current with { FavoriteTracks = WithLikeState(current.FavoriteTracks, track, isLiked) };
            });

            return isLiked;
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

        internal async Task LoadAllOwnedTracksAsync(SessionLease lease)
        {
            EnsureLease(lease);
            var userId = lease.UserId ?? throw new SignInRequiredException();
            var request = BeginRefresh(_refreshVersions.BeginOwnedTracks);
            var tracks = await _pageLoader.FetchAllPagesAsync(
                lease,
                (page, size, token) => _api.Tracks.GetUserTracksAsync(userId, page, size, token));
            lease.ThrowIfStale();

            TryCommitRefresh(lease, request, new LibrarySections { OwnedTracks = OwnedBy(userId, tracks) });
        }

        internal void UpsertPlaylistUnderLease(SessionLease lease, Playlist playlist) =>
            Commit(lease, current =>
            {
                _refreshVersions.InvalidatePlaylists();

                var playlists = current.Playlists.ToList();
                var index = playlists.FindIndex(item => item.Playlist.Id == playlist.Id);
                if (index < 0)
                    playlists.Add(new PlaylistSummary(playlist, playlist.TrackCount));
                else
                    playlists[index] = new PlaylistSummary(playlist, playlist.TrackCount ?? playlists[index].TrackCount);

                return current with { Playlists = playlists.ToArray() };
            });

        internal void UpdateOwnedTracksUnderLease(SessionLease lease, IEnumerable<Track> tracks) =>
            Commit(lease, current =>
            {
                _refreshVersions.InvalidateOwnedTracks();

                return current with { IsLoaded = true, OwnedTracks = OwnedBy(lease.UserId, tracks) };
            });

        internal void ReplaceTrackUnderLease(SessionLease lease, Track track) =>
            CommitTracks(lease, tracks => tracks.Select(item => item.Id == track.Id ? track : item));

        internal void RemoveTrackUnderLease(SessionLease lease, Guid trackId) =>
            CommitTracks(lease, tracks => tracks.Where(track => track.Id != trackId));

        internal void RemovePlaylistUnderLease(SessionLease lease, Guid playlistId) =>
            Commit(lease, current =>
            {
                _refreshVersions.InvalidatePlaylists();

                return current with
                {
                    Playlists = current.Playlists.Where(item => item.Playlist.Id != playlistId).ToArray()
                };
            });

        static Track[] OwnedBy(string? userId, IEnumerable<Track> tracks) =>
            tracks.Where(track => track.OwnerUserId == userId).ToArray();

        static Track[] WithLikeState(IReadOnlyList<Track> favorites, Track track, bool isLiked)
        {
            if (!isLiked)
                return favorites.Where(item => item.Id != track.Id).ToArray();

            return favorites.Any(item => item.Id == track.Id) ? favorites.ToArray() : [.. favorites, track];
        }

        void CommitTracks(SessionLease lease, Func<IReadOnlyList<Track>, IEnumerable<Track>> change) =>
            Commit(lease, current =>
            {
                if (current.IsLoaded)
                    _refreshVersions.InvalidateTracks();

                return current with
                {
                    OwnedTracks = change(current.OwnedTracks).ToArray(),
                    FavoriteTracks = change(current.FavoriteTracks).ToArray()
                };
            });

        bool TryCommitRefresh(SessionLease lease, LibraryRefreshRequest request, LibrarySections sections)
        {
            var isApplied = false;
            Commit(lease, current =>
            {
                var ownsTracks = _refreshVersions.IsCurrent(request.OwnedTracks, LibraryRefreshSection.OwnedTracks);
                var ownsFavorites = _refreshVersions.IsCurrent(request.Favorites, LibraryRefreshSection.Favorites);
                var ownsPlaylists = _refreshVersions.IsCurrent(request.Playlists, LibraryRefreshSection.Playlists);
                var ownsAlbums = _refreshVersions.IsCurrent(request.Albums, LibraryRefreshSection.Albums);
                isApplied = ownsTracks || ownsFavorites || ownsPlaylists || ownsAlbums;
                if (!isApplied)
                    return current;

                return current with
                {
                    IsLoaded = true,
                    OwnedTracks = ownsTracks && sections.OwnedTracks != null
                        ? sections.OwnedTracks
                        : current.OwnedTracks,
                    FavoriteTracks = ownsFavorites && sections.FavoriteTracks != null
                        ? _favoriteOverrides.Merge(sections.FavoriteTracks)
                        : current.FavoriteTracks,
                    Playlists = ownsPlaylists && sections.Playlists != null
                        ? sections.Playlists
                        : current.Playlists,
                    Albums = ownsAlbums && sections.Albums != null
                        ? sections.Albums
                        : current.Albums
                };
            });

            return isApplied;
        }

        void Commit(SessionLease lease, Func<LibrarySnapshot, LibrarySnapshot> change)
        {
            LibrarySnapshot next;
            lock (_sync)
            {
                EnsureLease(lease);

                var current = SnapshotFor(lease.UserId, lease.Generation);
                next = change(current);
                if (ReferenceEquals(next, current))
                    return;

                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);
        }

        LibrarySnapshot SnapshotFor(string? accountId, long generation)
        {
            if (!string.Equals(_snapshot.AccountId, accountId, StringComparison.Ordinal))
                return new LibrarySnapshot(accountId, generation);

            return _snapshot.SessionGeneration == generation
                ? _snapshot
                : _snapshot with { SessionGeneration = generation };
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

        void OnSessionChanged(SessionChange change)
        {
            LibrarySnapshot next;
            lock (_sync)
            {
                if (_disposed || !IsCurrentChange(change))
                    return;

                _refreshVersions.InvalidateAll();
                if (change.IdentityChanged)
                    _favoriteOverrides.Clear();

                next = SnapshotFor(change.AccountId, change.Generation);
                _snapshot = next;
            }

            RaiseSnapshotChangedIfCurrent(next);
        }

        bool IsCurrentChange(SessionChange change) =>
            change.Generation == _session.Generation
            && string.Equals(change.AccountId, _session.AccountId, StringComparison.Ordinal);

        void EnsureLease(SessionLease lease)
        {
            if (!ReferenceEquals(lease.Owner, _session))
                throw new InvalidOperationException("The session lease belongs to a different SessionState.");

            lock (_sync)
                ObjectDisposedException.ThrowIf(_disposed, this);

            lease.ThrowIfStale();
        }

        void RaiseSnapshotChangedIfCurrent(LibrarySnapshot snapshot)
        {
            var handlers = SnapshotChanged;
            if (handlers == null)
                return;

            foreach (Action<LibrarySnapshot> handler in handlers.GetInvocationList())
            {
                if (!IsCurrentSnapshot(snapshot))
                    return;

                try
                {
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
