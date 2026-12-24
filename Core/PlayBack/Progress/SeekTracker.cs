namespace Musify.Native.Core.PlayBack.Progress
{
    public sealed class SeekTracker(TimeProvider time)
    {
        const double ToleranceSeconds = 0.5;

        static readonly TimeSpan _confirmationTimeout = TimeSpan.FromSeconds(3);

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

        sealed record PendingSeek(double TargetSeconds, double PreviousPositionSeconds, long RequestedAt);
    }
}
