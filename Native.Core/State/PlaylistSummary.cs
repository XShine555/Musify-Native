using Native.Core.Models;

namespace Native.Core.State;

public sealed class PlaylistSummary
{
    public PlaylistSummary(Playlist playlist, int? trackCount)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        if (trackCount < 0) throw new ArgumentOutOfRangeException(nameof(trackCount));
        Playlist = LibrarySnapshot.ClonePlaylist(playlist);
        TrackCount = trackCount;
    }

    public Playlist Playlist { get; }
    public int? TrackCount { get; }
}
