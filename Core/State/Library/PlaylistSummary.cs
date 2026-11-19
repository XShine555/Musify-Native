using Musify.Native.Core.Models.Playlists;

namespace Musify.Native.Core.State.Library
{
    public sealed class PlaylistSummary
    {
        public PlaylistSummary(Playlist playlist, int? trackCount)
        {
            ArgumentNullException.ThrowIfNull(playlist);
            if (trackCount < 0)
                throw new ArgumentOutOfRangeException(nameof(trackCount));

            Playlist = LibrarySnapshot.ClonePlaylist(playlist);
            TrackCount = trackCount;
        }

        public Playlist Playlist { get; }

        public int? TrackCount { get; }
    }
}
