namespace Musify.Native.Core.Services.Navigation
{
    public interface INavigationGuard
    {
        bool CanNavigate(NativeRoute route);
    }
}
