namespace Musify.Native.Core.PlayBack.Progress
{
    public sealed class RemotePlayBackClock(TimeProvider time)
    {
        static readonly TimeSpan _interval = TimeSpan.FromSeconds(1);

        ITimer? _timer;

        double _baseSeconds;

        long _startedAt;

        public event Action? Elapsed;

        public bool IsRunning => _timer != null;

        public double PositionSeconds => _baseSeconds + time.GetElapsedTime(_startedAt).TotalSeconds;

        public void Start(double positionSeconds)
        {
            Stop();
            MoveTo(positionSeconds);
            _timer = time.CreateTimer(_ => Elapsed?.Invoke(), state: null, _interval, _interval);
        }

        public void MoveTo(double positionSeconds)
        {
            _baseSeconds = positionSeconds;
            _startedAt = time.GetTimestamp();
        }

        public void Stop()
        {
            var timer = _timer;
            _timer = null;
            timer?.Dispose();
        }
    }
}
