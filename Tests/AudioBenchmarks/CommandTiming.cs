namespace Musify.Native.AudioBenchmarks
{
    // Timestamps are taken on the UI thread right before and right after the command, so the difference is how long
    // the command blocked the UI.
    sealed record CommandTiming(long StartTimestamp, long EndTimestamp)
    {
        public double BlockedMilliseconds => TimeProvider.System.GetElapsedTime(StartTimestamp, EndTimestamp).TotalMilliseconds;
    }
}
