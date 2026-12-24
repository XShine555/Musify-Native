namespace Musify.Native.Core.Services.Navigation
{
    public sealed class NavigationService : INavigationService
    {
        static readonly NavigationTarget _home = new NavigationTarget(NativeRoute.Home);

        readonly List<INavigationGuard> _guards = [];

        readonly List<NavigationTarget> _history = [];

        NavigationTarget _current = _home;

        NavigationTarget? _base = _home;

        NavigationTarget? _beneathEditor;

        public NativeRoute CurrentRoute => _current.Route;

        public NativeRoute? PreviousRoute => Previous?.Route;

        public NavigationDirection LastDirection { get; private set; } = NavigationDirection.Forward;

        public event Action<NativeRoute>? NavigationRequested;

        public event Action<NavigationTarget>? ReturnedTo;

        public event Action? AccountRequested;

        NavigationTarget? Previous => _history.LastOrDefault();

        public void AddGuard(INavigationGuard guard) => _guards.Add(guard);

        public void RemoveGuard(INavigationGuard guard) => _guards.Remove(guard);

        public bool Navigate(NativeRoute route, bool recordHistory) =>
            Navigate(new NavigationTarget(route), recordHistory);

        public bool Navigate(NavigationTarget target, bool recordHistory)
        {
            if (target.Route == NativeRoute.Unknown)
                throw new ArgumentOutOfRangeException(nameof(target), target, "A route is required.");

            if (!IsAllowed(target.Route))
                return false;

            if (target.Route == NativeRoute.Account)
            {
                AccountRequested?.Invoke();
                return true;
            }

            if (IsTransient(target.Route))
                RememberBeneathEditor();
            else
                ReplacePage(target, recordHistory);

            LastDirection = NavigationDirection.Forward;
            _current = target;
            NavigationRequested?.Invoke(target.Route);

            return true;
        }

        public bool GoBack()
        {
            var target = _beneathEditor ?? Previous;
            if (target == null || !IsAllowed(target.Route))
                return false;

            if (_beneathEditor == null)
            {
                RemovePrevious();
                _base = target;
            }

            _beneathEditor = null;
            LastDirection = NavigationDirection.Back;
            _current = target;
            ReturnedTo?.Invoke(target);
            NavigationRequested?.Invoke(target.Route);

            return true;
        }

        public bool GoBackOrHome() =>
            GoBack() || (CurrentRoute != NativeRoute.Home && Navigate(NativeRoute.Home, recordHistory: false));

        public void Forget(NavigationTarget target)
        {
            _history.RemoveAll(entry => entry == target);
            if (_base == target)
                _base = null;

            if (_beneathEditor == target)
                _beneathEditor = null;
        }

        public void ClearHistory()
        {
            _history.Clear();
            _beneathEditor = null;
            if (_base == null || _base != new NavigationTarget(_base.Route))
                _base = _home;
        }

        void RememberBeneathEditor()
        {
            if (!IsTransient(_current.Route))
                _beneathEditor = _current;
        }

        void ReplacePage(NavigationTarget target, bool recordHistory)
        {
            _beneathEditor = null;
            if (recordHistory && target != _base && target != _current)
                RecordBase();

            if (target.Route == NativeRoute.Queue)
                return;

            _base = target;
            if (Previous == target)
                RemovePrevious();
        }

        void RecordBase()
        {
            if (_base != null && _base != Previous)
                _history.Add(_base);
        }

        void RemovePrevious() => _history.RemoveAt(_history.Count - 1);

        bool IsAllowed(NativeRoute route) => _guards.All(guard => guard.CanNavigate(route));

        static bool IsTransient(NativeRoute route) =>
            route == NativeRoute.PlaylistEditor || route == NativeRoute.TrackEditor || route == NativeRoute.AlbumEditor;
    }
}
