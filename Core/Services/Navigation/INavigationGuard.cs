namespace Musify.Native.Core.Services.Navigation
{
    // Vetoes a navigation. Navigation happens only when every registered guard allows the route.
    public interface INavigationGuard
    {
        bool CanNavigate(NativeRoute route);
    }
}
