namespace Musify.Native.Core.PlayBack.Progress
{
    public sealed class SeekTracker(TimeProvider time)
    {
        const double ToleranceSeconds = 0.5;

        const int MaximumOwnTargets = 8;

        static readonly TimeSpan _confirmationTimeout = TimeSpan.FromSeconds(3);

        readonly List<double> _ownTargets = [];

        PendingSeek? _pending;

        public void Begin(double targetSeconds, double previousPositionSeconds) =>
            _pending = new PendingSeek(targetSeconds, previousPositionSeconds, time.GetTimestamp());

        public void Complete() => _pending = null;

        public bool IsWaitingFor(double enginePositionSeconds)
        {
            var pending = _pending;
            if (pending == null || time.GetElapsedTime(pending.RequestedAt) >= _confirmationTimeout)
                return false;

            var isStale = enginePositionSeconds == pending.PreviousPositionSeconds
                && enginePositionSeconds != pending.TargetSeconds;

            return isStale || Math.Abs(enginePositionSeconds - pending.TargetSeconds) > ToleranceSeconds;
        }

        public void RememberOwn(double targetSeconds)
        {
            _ownTargets.Add(targetSeconds);
            if (_ownTargets.Count > MaximumOwnTargets)
                _ownTargets.RemoveAt(0);
        }

        public bool TryConsumeOwnEcho(double positionSeconds)
        {
            var index = _ownTargets.FindIndex(target => Math.Abs(target - positionSeconds) < ToleranceSeconds);
            if (index < 0)
                return false;

            _ownTargets.RemoveRange(0, index + 1);

            return true;
        }

        public void Reset()
        {
            _ownTargets.Clear();
            _pending = null;
        }

        sealed record PendingSeek(double TargetSeconds, double PreviousPositionSeconds, long RequestedAt);
    }
}
