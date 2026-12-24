namespace Musify.Native.Core.PlayBack.Progress
{
    public sealed class OwnSeekEchoes
    {
        const double ToleranceSeconds = 0.5;

        const int MaximumTargets = 8;

        readonly List<double> _targets = [];

        public void Remember(double targetSeconds)
        {
            _targets.Add(targetSeconds);
            if (_targets.Count > MaximumTargets)
                _targets.RemoveAt(0);
        }

        public bool TryConsume(double positionSeconds)
        {
            var index = _targets.FindIndex(target => Math.Abs(target - positionSeconds) < ToleranceSeconds);
            if (index < 0)
                return false;

            _targets.RemoveRange(0, index + 1);

            return true;
        }

        public void Clear() => _targets.Clear();
    }
}
