namespace Native.Core.State;

internal sealed record LibraryPlaylistReadResult(
    IReadOnlyList<PlaylistSummary>? Playlists,
    bool PlaylistEndpointSucceeded,
    Exception? Error);
