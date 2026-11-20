using System.Diagnostics;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.Core.PlayBack
{
    public sealed class ListenTracker(
        BackgroundWork background,
        Func<Guid, double, Task> submitProgress,
        Action<Exception>? reportError,
        Func<double>? elapsedSeconds) : IDisposable
    {
        sealed class Session(Guid id)
        {
            public Guid Id { get; } = id;

            public double PlayedSeconds { get; set; }

            public double AcknowledgedSeconds { get; set; }
        }

        const double FlushIntervalSeconds = 30;

        readonly List<Session> _sessions = [];

        readonly SemaphoreSlim _flushLock = new SemaphoreSlim(1, 1);

        readonly Stopwatch _clock = Stopwatch.StartNew();

        Session? _current;

        double? _previousPosition;

        double _previousObservation;

        double _lastFlush;

        double ElapsedSeconds => elapsedSeconds?.Invoke() ?? _clock.Elapsed.TotalSeconds;

        public void Begin(Guid? listenId)
        {
            _current = listenId.HasValue ? new Session(listenId.Value) : null;

            if (_current != null)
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

            if (_current != null && _previousPosition.HasValue && state.IsPlaying)
            {
                var elapsed = state.PositionSeconds - _previousPosition.Value;
                var wallTime = now - _previousObservation;

                if (elapsed > 0 && elapsed <= 2.5)
                {
                    _current.PlayedSeconds += Math.Min(elapsed, wallTime);
                }
            }

            _previousPosition = state.IsPlaying ? state.PositionSeconds : null;
            _previousObservation = now;

            if (now - _lastFlush >= FlushIntervalSeconds)
            {
                _lastFlush = now;
                background.Run(_ => FlushAsync(), "Flush listen progress");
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

        public void Dispose() => _flushLock.Dispose();
    }
}
