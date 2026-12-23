using System.Diagnostics;

namespace Musify.Native.Shared.Behaviors
{
    public static class HoldGesture
    {
        const long SuppressionMilliseconds = 800;

        static long _suppressedUntilTimestamp;

        public static bool IsReleaseSuppressed => Stopwatch.GetTimestamp() < _suppressedUntilTimestamp;

        public static void SuppressRelease() =>
            _suppressedUntilTimestamp = Stopwatch.GetTimestamp() + SuppressionMilliseconds * Stopwatch.Frequency / 1000;

        public static void Clear() => _suppressedUntilTimestamp = 0;
    }
}
