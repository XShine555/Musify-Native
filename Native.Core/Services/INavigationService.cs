namespace Native.Core.Services;

public interface INavigationService
{
    NativeRoute CurrentRoute { get; }
    NativeRoute? PreviousRoute { get; }
    event Action<NativeRoute>? NavigationRequested;
    void SetGuard(Func<NativeRoute, bool>? guard);
    bool Navigate(NativeRoute route, bool recordHistory = true);
    bool GoBack();
}
