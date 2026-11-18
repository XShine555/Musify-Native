namespace Native.Core.Services.Navigation
{
    public sealed class NavigationService : INavigationService
    {
        private readonly Stack<NativeRoute> _history = new();

        private Func<NativeRoute, bool>? _guard;

        private NativeRoute _baseRoute = NativeRoute.Home;

        public NativeRoute CurrentRoute { get; private set; } = NativeRoute.Home;

        public NativeRoute? PreviousRoute => _history.TryPeek(out var previous) ? previous : null;

        public event Action<NativeRoute>? NavigationRequested;

        public void SetGuard(Func<NativeRoute, bool>? guard) => _guard = guard;

        public bool Navigate(NativeRoute route, bool recordHistory)
        {
            if (_guard is not null && !_guard(route))
                return false;

            if (route == NativeRoute.Account)
            {
                NavigationRequested?.Invoke(route);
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

            CurrentRoute = route;
            NavigationRequested?.Invoke(route);

            return true;
        }

        public bool GoBack()
        {
            if (!_history.TryPeek(out var previous) || (_guard is not null && !_guard(previous)))
                return false;

            _history.Pop();
            CurrentRoute = previous;
            _baseRoute = previous;
            NavigationRequested?.Invoke(previous);

            return true;
        }

        private static bool IsTransient(NativeRoute route) =>
            route is NativeRoute.PlaylistEditor or NativeRoute.TrackEditor or NativeRoute.AlbumEditor;
    }
}
