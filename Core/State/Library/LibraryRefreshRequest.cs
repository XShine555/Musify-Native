namespace Musify.Native.Core.State.Library
{
    sealed record LibraryRefreshRequest(
        long OwnedTracks,
        long Favorites,
        long Playlists,
        long Albums);
}
