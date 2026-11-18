using Native.Core.Models.Playlists;

namespace Native.Core.State.Library
{
    public sealed record PlaylistWriteResult(Playlist Playlist, Exception? RefreshError);
}
