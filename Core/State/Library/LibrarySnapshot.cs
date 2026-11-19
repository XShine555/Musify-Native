using System.Collections.ObjectModel;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.State.Library
{
    public sealed class LibrarySnapshot
    {
        readonly HashSet<Guid> _likedTrackIdLookup;

        internal LibrarySnapshot(
            long revision,
            string? accountId,
            long sessionGeneration,
            bool isLoaded,
            IEnumerable<Track> ownedTracks,
            IEnumerable<Track> favoriteTracks,
            IEnumerable<PlaylistSummary> playlists,
            IEnumerable<Album> albums)
        {
            Revision = revision;
            AccountId = accountId;
            SessionGeneration = sessionGeneration;
            IsLoaded = isLoaded;
            OwnedTracks = ReadOnly(ownedTracks.Select(CloneTrack));
            FavoriteTracks = ReadOnly(favoriteTracks.Select(CloneTrack));

            var likedIds = FavoriteTracks.Select(track => track.Id).Distinct().ToArray();
            LikedTrackIds = ReadOnly(likedIds);
            _likedTrackIdLookup = likedIds.ToHashSet();

            Playlists = ReadOnly(playlists.Select(summary => new PlaylistSummary(summary.Playlist, summary.TrackCount)));
            Albums = ReadOnly(albums.Select(CloneAlbum));
        }

        public long Revision { get; }

        public string? AccountId { get; }

        public long SessionGeneration { get; }

        public bool IsLoaded { get; }

        public IReadOnlyList<Track> OwnedTracks { get; }

        public IReadOnlyList<Track> FavoriteTracks { get; }

        public IReadOnlyList<Guid> LikedTrackIds { get; }

        public IReadOnlyList<PlaylistSummary> Playlists { get; }

        public IReadOnlyList<Album> Albums { get; }

        public bool IsLiked(Guid trackId) => _likedTrackIdLookup.Contains(trackId);

        internal static Track CloneTrack(Track track) => track with { Tags = ReadOnly(track.Tags?.ToArray() ?? []) };

        internal static Playlist ClonePlaylist(Playlist playlist) =>
            playlist with { CoverTrackIds = ReadOnly(playlist.CoverTrackIds?.ToArray() ?? []) };

        internal static Album CloneAlbum(Album album) =>
            album with { CoverTrackIds = ReadOnly(album.CoverTrackIds?.ToArray() ?? []) };

        static ReadOnlyCollection<T> ReadOnly<T>(IEnumerable<T> values) =>
            Array.AsReadOnly(values.ToArray());
    }
}
