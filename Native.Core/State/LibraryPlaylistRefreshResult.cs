namespace Native.Core.State;

public sealed record LibraryPlaylistRefreshResult(bool PlaylistEndpointSucceeded, Exception? Error);
