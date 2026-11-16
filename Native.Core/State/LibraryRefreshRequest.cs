namespace Native.Core.State;

internal sealed record LibraryRefreshRequest(
    long OwnedTracks,
    long Favorites,
    long Playlists,
    long Albums);
