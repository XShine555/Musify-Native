namespace Musify.Native.Core.Services.Navigation
{
    public interface INavigationService
    {
        NativeRoute CurrentRoute { get; }

        NativeRoute? PreviousRoute { get; }

        NavigationDirection LastDirection { get; }

        event Action<NativeRoute>? NavigationRequested;

        event Action<NavigationTarget>? ReturnedTo;

        event Action? AccountRequested;

        void AddGuard(INavigationGuard guard);

        void RemoveGuard(INavigationGuard guard);

        bool Navigate(NativeRoute route, bool recordHistory);

        bool Navigate(NavigationTarget target, bool recordHistory);

        bool GoBack();

        bool GoBackOrHome();

        void Forget(NavigationTarget target);

        void ClearHistory();
    }
}
