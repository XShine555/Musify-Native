using Musify.Native.Core.Models.Playlists;

namespace Musify.Native.Core.State.Library
{
    public sealed record PlaylistWriteResult(Playlist Playlist, Exception? RefreshError);
}
