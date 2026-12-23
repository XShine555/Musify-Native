namespace Musify.Native.Core.Services.Ui
{
    public sealed class SearchDebouncer : IDisposable
    {
        public static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(250);

        public static readonly TimeSpan NavigationDelay = TimeSpan.FromMilliseconds(400);

        readonly IUiDispatcher _dispatcher;

        readonly TimeSpan _delay;

        readonly Action _refresh;

        readonly ITimer _timer;

        int _generation;

        bool _isDisposed;

        public SearchDebouncer(TimeProvider time, IUiDispatcher dispatcher, TimeSpan delay, Action refresh)
        {
            _dispatcher = dispatcher;
            _delay = delay;
            _refresh = refresh;
            _timer = time.CreateTimer(OnTimerElapsed, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public void Request()
        {
            if (_isDisposed)
                return;

            Interlocked.Increment(ref _generation);
            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        }

        public void Cancel()
        {
            if (_isDisposed)
                return;

            Interlocked.Increment(ref _generation);
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _timer.Dispose();
        }

        void OnTimerElapsed(object? state)
        {
            var generation = Volatile.Read(ref _generation);

            _dispatcher.Post(() =>
            {
                if (!_isDisposed && generation == Volatile.Read(ref _generation))
                    _refresh();
            });
        }
    }
}
