namespace Musify.Native.Core.Services.Navigation
{
    public static class NativeRouteExtensions
    {
        public static bool IsAdministration(this NativeRoute route) => route == NativeRoute.AdminOverview
            || route == NativeRoute.AdminSongs
            || route == NativeRoute.AdminPlaylists
            || route == NativeRoute.AdminAlbums
            || route == NativeRoute.AdminUsers
            || route == NativeRoute.AdminActivity;
    }
}
