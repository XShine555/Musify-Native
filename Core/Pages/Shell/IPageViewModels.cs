using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Core.Pages.Shell
{
    // Answers which view model a route shows, so the shell never builds one itself.
    public interface IPageViewModels
    {
        // Pages that live one navigation get a new view model on every call; the others share the view model of
        // their feature. Routes that are no page (Account) are not valid.
        object Create(NativeRoute route);
    }
}
