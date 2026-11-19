namespace Musify.Native.Core.State.Library
{
    public sealed record LibraryPlaylistRefreshResult(bool PlaylistEndpointSucceeded, Exception? Error);
}
