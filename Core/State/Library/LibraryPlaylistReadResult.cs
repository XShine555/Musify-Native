namespace Musify.Native.Core.State.Library
{
    sealed record LibraryPlaylistReadResult(
        IReadOnlyList<PlaylistSummary>? Playlists,
        bool PlaylistEndpointSucceeded,
        Exception? Error);
}
