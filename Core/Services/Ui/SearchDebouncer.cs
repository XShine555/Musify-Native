namespace Musify.Native.Core.Services.Ui
{
    // Runs one refresh on the UI dispatcher after the requests stop for the delay, so typing does not rebuild a
    // list per keystroke. The timer is owned here and stopped by Cancel or Dispose, so no task is left unowned.
    public sealed class SearchDebouncer : IDisposable
    {
        public static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(250);

        readonly IUiDispatcher _dispatcher;

        readonly Action _refresh;

        readonly ITimer _timer;

        int _generation;

        bool _isDisposed;

        public SearchDebouncer(TimeProvider time, IUiDispatcher dispatcher, Action refresh)
        {
            _dispatcher = dispatcher;
            _refresh = refresh;
            _timer = time.CreateTimer(OnTimerElapsed, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public void Request()
        {
            if (_isDisposed)
                return;

            Interlocked.Increment(ref _generation);
            _timer.Change(SearchDelay, Timeout.InfiniteTimeSpan);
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
