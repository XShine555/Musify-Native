using System.Collections.Generic;

namespace Musify.Native.AudioBenchmarks
{
    sealed record BenchmarkMetric(
        string Group,
        string Name,
        string Meaning,
        IReadOnlyList<double> SamplesMilliseconds,
        int TimeoutCount,
        MetricStatistics Statistics);
}
