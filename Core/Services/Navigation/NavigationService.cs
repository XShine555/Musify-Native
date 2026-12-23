namespace Musify.Native.Core.Services.Navigation
{
    public sealed class NavigationService : INavigationService
    {
        readonly Stack<NativeRoute> _history = new Stack<NativeRoute>();

        readonly List<INavigationGuard> _guards = [];

        NativeRoute _baseRoute = NativeRoute.Home;

        public NativeRoute CurrentRoute { get; private set; } = NativeRoute.Home;

        public NativeRoute? PreviousRoute => _history.TryPeek(out var previous) ? previous : null;

        public NavigationDirection LastDirection { get; private set; } = NavigationDirection.Forward;

        public event Action<NativeRoute>? NavigationRequested;

        public event Action? AccountRequested;

        public void AddGuard(INavigationGuard guard) => _guards.Add(guard);

        public void RemoveGuard(INavigationGuard guard) => _guards.Remove(guard);

        public bool Navigate(NativeRoute route, bool recordHistory)
        {
            if (route == NativeRoute.Unknown)
                throw new ArgumentOutOfRangeException(nameof(route), route, "A route is required.");

            if (!IsAllowed(route))
                return false;

            if (route == NativeRoute.Account)
            {
                AccountRequested?.Invoke();
                return true;
            }

            if (recordHistory && route == NativeRoute.Queue)
            {
                if (CurrentRoute != NativeRoute.Queue && _baseRoute != NativeRoute.Queue)
                    _history.Push(_baseRoute);
            }
            else if (!IsTransient(route) && route != NativeRoute.Queue)
            {
                if (recordHistory && _baseRoute != route)
                    _history.Push(_baseRoute);

                _baseRoute = route;
            }

            LastDirection = NavigationDirection.Forward;
            CurrentRoute = route;
            NavigationRequested?.Invoke(route);

            return true;
        }

        public bool GoBack()
        {
            if (!_history.TryPeek(out var previous) || !IsAllowed(previous))
                return false;

            _history.Pop();
            LastDirection = NavigationDirection.Back;
            CurrentRoute = previous;
            _baseRoute = previous;
            NavigationRequested?.Invoke(previous);

            return true;
        }

        bool IsAllowed(NativeRoute route) => _guards.All(guard => guard.CanNavigate(route));

        static bool IsTransient(NativeRoute route) =>
            route == NativeRoute.PlaylistEditor || route == NativeRoute.TrackEditor || route == NativeRoute.AlbumEditor;
    }
}
