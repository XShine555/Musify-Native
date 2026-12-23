using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.State.Library
{
    sealed record LibrarySections
    {
        public IReadOnlyList<Track>? OwnedTracks { get; init; }

        public IReadOnlyList<Track>? FavoriteTracks { get; init; }

        public IReadOnlyList<PlaylistSummary>? Playlists { get; init; }

        public IReadOnlyList<Album>? Albums { get; init; }
    }
}
