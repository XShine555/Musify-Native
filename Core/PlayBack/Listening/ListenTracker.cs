using Musify.Native.Core.Services.Background;

namespace Musify.Native.Core.PlayBack.Listening
{
    public sealed class ListenTracker(
        BackgroundWork background,
        IListenProgressSink sink,
        TimeProvider timeProvider) : IDisposable
    {
        sealed class Session(Guid id)
        {
            public Guid Id { get; } = id;

            public double PlayedSeconds { get; set; }

            public double AcknowledgedSeconds { get; set; }
        }

        const double FlushIntervalSeconds = 30;

        const double MaximumTickGapSeconds = 2.5;

        readonly List<Session> _sessions = [];

        readonly SemaphoreSlim _flushLock = new SemaphoreSlim(1, 1);

        readonly long _startTimestamp = timeProvider.GetTimestamp();

        Session? _current;

        double? _previousPosition;

        double _previousObservation;

        double _lastFlush;

        double ElapsedSeconds => timeProvider.GetElapsedTime(_startTimestamp).TotalSeconds;

        public void Begin(Guid? listenId)
        {
            _current = listenId.HasValue ? new Session(listenId.Value) : null;

            if (_current != null)
                _sessions.Add(_current);

            Interrupt();
            _lastFlush = ElapsedSeconds;
        }

        public void Interrupt() => _previousPosition = null;

        public async Task ResetAsync(CancellationToken cancellationToken)
        {
            await _flushLock.WaitAsync(cancellationToken);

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

        public void Observe(MediaPlayBackState state)
        {
            var now = ElapsedSeconds;

            if (_current != null && _previousPosition.HasValue && state.IsPlaying)
            {
                var elapsed = state.PositionSeconds - _previousPosition.Value;
                var wallTime = now - _previousObservation;

                if (elapsed > 0 && elapsed <= MaximumTickGapSeconds)
                {
                    _current.PlayedSeconds += Math.Min(elapsed, wallTime);
                }
            }

            _previousPosition = state.IsPlaying ? state.PositionSeconds : null;
            _previousObservation = now;

            if (now - _lastFlush >= FlushIntervalSeconds)
            {
                _lastFlush = now;
                background.Run(FlushAsync, "Flush listen progress");
            }
        }

        public async Task FlushAsync(CancellationToken cancellationToken)
        {
            if (!await _flushLock.WaitAsync(0, cancellationToken))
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
                            await sink.SubmitAsync(session.Id, playedSeconds, cancellationToken);
                            session.AcknowledgedSeconds = playedSeconds;
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception error)
                        {
                            sink.ReportFailure(error);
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
