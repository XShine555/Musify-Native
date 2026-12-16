namespace Musify.Native.Core.Services.Navigation
{
    public interface INavigationService
    {
        NativeRoute CurrentRoute { get; }

        NativeRoute? PreviousRoute { get; }

        event Action<NativeRoute>? NavigationRequested;

        // The account is not a page: it opens the signed-in profile or starts the sign-in, which the account owner decides.
        event Action? AccountRequested;

        void AddGuard(INavigationGuard guard);

        void RemoveGuard(INavigationGuard guard);

        bool Navigate(NativeRoute route, bool recordHistory);

        bool GoBack();
    }
}
