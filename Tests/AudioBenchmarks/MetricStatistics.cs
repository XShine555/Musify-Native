using System;
using System.Collections.Generic;
using System.Linq;

namespace Musify.Native.AudioBenchmarks
{
    sealed record MetricStatistics(
        int Count,
        double MinMilliseconds,
        double MedianMilliseconds,
        double MeanMilliseconds,
        double P95Milliseconds,
        double MaxMilliseconds)
    {
        public static MetricStatistics From(IReadOnlyList<double> samples)
        {
            if (samples.Count == 0)
                return new MetricStatistics(0, 0, 0, 0, 0, 0);

            var sorted = samples.Order().ToArray();

            return new MetricStatistics(
                sorted.Length,
                sorted[0],
                Percentile(sorted, 0.5),
                sorted.Average(),
                Percentile(sorted, 0.95),
                sorted[^1]);
        }

        static double Percentile(double[] sorted, double fraction)
        {
            var position = (sorted.Length - 1) * fraction;
            var lower = (int)Math.Floor(position);
            var upper = (int)Math.Ceiling(position);

            return sorted[lower] + ((sorted[upper] - sorted[lower]) * (position - lower));
        }
    }
}
