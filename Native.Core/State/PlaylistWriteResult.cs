using Native.Core.Models;

namespace Native.Core.State;

public sealed record PlaylistWriteResult(Playlist Playlist, Exception? RefreshError);
