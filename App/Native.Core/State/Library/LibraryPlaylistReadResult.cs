namespace Native.Core.State.Library
{
    internal sealed record LibraryPlaylistReadResult(
        IReadOnlyList<PlaylistSummary>? Playlists,
        bool PlaylistEndpointSucceeded,
        Exception? Error);
}
