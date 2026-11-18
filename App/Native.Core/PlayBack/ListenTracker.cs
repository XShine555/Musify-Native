using System.Diagnostics;

namespace Native.Core.PlayBack
{
    /// <summary>Reports cumulative audible time, excluding seeks and paused intervals.</summary>
    public sealed class ListenTracker(
        Func<Guid, double, Task> submitProgress,
        Action<Exception>? reportError,
        Func<double>? elapsedSeconds)
    {
        private sealed class Session(Guid id)
        {
            public Guid Id { get; } = id;

            public double PlayedSeconds { get; set; }

            public double AcknowledgedSeconds { get; set; }
        }

        private readonly List<Session> _sessions = [];

        private readonly SemaphoreSlim _flushLock = new(1, 1);

        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private Session? _current;

        private double? _previousPosition;

        private double _previousObservation;

        private double _lastFlush;

        private double ElapsedSeconds => elapsedSeconds?.Invoke() ?? _clock.Elapsed.TotalSeconds;

        public void Begin(Guid? listenId)
        {
            _current = listenId is Guid id ? new Session(id) : null;
            if (_current is not null)
                _sessions.Add(_current);

            Interrupt();
            _lastFlush = ElapsedSeconds;
        }

        public void Interrupt() => _previousPosition = null;

        public async Task ResetAsync()
        {
            await _flushLock.WaitAsync();

            try
            {
                _sessions.Clear();
                _current = null;
                Interrupt();
            }
            finally
            {
                _flushLock.Release();
            }
        }

        public void Observe(MediaPlaybackState state)
        {
            var now = ElapsedSeconds;

            if (_current is not null && _previousPosition is double previous && state.IsPlaying)
            {
                var elapsed = state.PositionSeconds - previous;
                var wallTime = now - _previousObservation;

                if (elapsed > 0 && elapsed <= 2.5)
                {
                    _current.PlayedSeconds += Math.Min(elapsed, wallTime);
                }
            }

            _previousPosition = state.IsPlaying ? state.PositionSeconds : null;
            _previousObservation = now;

            if (now - _lastFlush >= 30)
            {
                _lastFlush = now;
                _ = FlushAsync();
            }
        }

        public async Task FlushAsync()
        {
            if (!await _flushLock.WaitAsync(0))
                return;

            try
            {
                foreach (var session in _sessions.ToArray())
                {
                    var playedSeconds = session.PlayedSeconds;

                    if (playedSeconds > session.AcknowledgedSeconds)
                    {
                        try
                        {
                            await submitProgress(session.Id, playedSeconds);
                            session.AcknowledgedSeconds = playedSeconds;
                        }
                        catch (Exception error)
                        {
                            reportError?.Invoke(error);
                            continue;
                        }
                    }

                    if (session != _current && session.PlayedSeconds <= session.AcknowledgedSeconds)
                    {
                        _sessions.Remove(session);
                    }
                }
            }
            finally
            {
                _flushLock.Release();
            }
        }
    }
}
