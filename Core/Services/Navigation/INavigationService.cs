namespace Musify.Native.Core.Services.Navigation
{
    public interface INavigationService
    {
        NativeRoute CurrentRoute { get; }

        NativeRoute? PreviousRoute { get; }

        NavigationDirection LastDirection { get; }

        event Action<NativeRoute>? NavigationRequested;

        event Action? AccountRequested;

        void AddGuard(INavigationGuard guard);

        void RemoveGuard(INavigationGuard guard);

        bool Navigate(NativeRoute route, bool recordHistory);

        bool GoBack();
    }
}
