namespace Native.Core.State.Library
{
    internal sealed record LibraryRefreshRequest(
        long OwnedTracks,
        long Favorites,
        long Playlists,
        long Albums);
}
