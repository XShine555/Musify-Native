namespace Musify.Native.Core.Services.Navigation
{
    public interface INavigationService
    {
        NativeRoute CurrentRoute { get; }

        NativeRoute? PreviousRoute { get; }

        event Action<NativeRoute>? NavigationRequested;

        void SetGuard(Func<NativeRoute, bool>? guard);

        bool Navigate(NativeRoute route, bool recordHistory);

        bool GoBack();
    }
}
