using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.State.Library
{
    public sealed record LibrarySnapshot
    {
        readonly IReadOnlyList<Track> _favoriteTracks = [];

        readonly HashSet<Guid> _likedTrackIds = [];

        internal LibrarySnapshot(string? accountId, long sessionGeneration)
        {
            AccountId = accountId;
            SessionGeneration = sessionGeneration;
        }

        public string? AccountId { get; }

        public long SessionGeneration { get; internal init; }

        public bool IsLoaded { get; internal init; }

        public IReadOnlyList<Track> OwnedTracks { get; internal init; } = [];

        public IReadOnlyList<Track> FavoriteTracks
        {
            get => _favoriteTracks;
            internal init
            {
                _favoriteTracks = value;
                _likedTrackIds = value.Select(track => track.Id).ToHashSet();
            }
        }

        public IReadOnlyList<PlaylistSummary> Playlists { get; internal init; } = [];

        public IReadOnlyList<Album> Albums { get; internal init; } = [];

        public bool IsLiked(Guid trackId) => _likedTrackIds.Contains(trackId);
    }
}
