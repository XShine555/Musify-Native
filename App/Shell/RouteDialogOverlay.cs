using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Shell
{
    public sealed class RouteDialogOverlay(INavigationService navigation) : IDismissibleOverlay
    {
        public bool TryDismiss() => navigation.GoBack();
    }
}
