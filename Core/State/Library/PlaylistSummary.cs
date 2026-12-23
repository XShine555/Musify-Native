using Musify.Native.Core.Models.Playlists;

namespace Musify.Native.Core.State.Library
{
    public sealed record PlaylistSummary(Playlist Playlist, int? TrackCount);
}
