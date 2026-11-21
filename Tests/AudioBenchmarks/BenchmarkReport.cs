using System;
using System.Collections.Generic;

namespace Musify.Native.AudioBenchmarks
{
    sealed record BenchmarkReport(
        DateTimeOffset CreatedAt,
        string Machine,
        string StreamDescription,
        int IterationCount,
        IReadOnlyList<BenchmarkMetric> Metrics);
}
