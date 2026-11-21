using System.Collections.Generic;
using System.Linq;

namespace Musify.Native.AudioBenchmarks
{
    sealed class MetricCollector
    {
        sealed record MetricKey(string Group, string Name, string Meaning);

        sealed class MetricSamples
        {
            public List<double> Values { get; } = [];

            public int TimeoutCount { get; set; }
        }

        readonly Dictionary<MetricKey, MetricSamples> _metrics = [];

        public void Add(string group, string name, string meaning, double milliseconds)
            => Get(group, name, meaning).Values.Add(milliseconds);

        // A missing sample means the expected state never arrived, which is a result by itself.
        public void AddTimeout(string group, string name, string meaning)
            => Get(group, name, meaning).TimeoutCount++;

        public void AddOrTimeout(string group, string name, string meaning, double? milliseconds)
        {
            if (milliseconds.HasValue)
                Add(group, name, meaning, milliseconds.Value);
            else
                AddTimeout(group, name, meaning);
        }

        public IReadOnlyList<BenchmarkMetric> Build()
            => _metrics
                .Select(entry => new BenchmarkMetric(
                    entry.Key.Group,
                    entry.Key.Name,
                    entry.Key.Meaning,
                    entry.Value.Values,
                    entry.Value.TimeoutCount,
                    MetricStatistics.From(entry.Value.Values)))
                .ToArray();

        MetricSamples Get(string group, string name, string meaning)
        {
            var key = new MetricKey(group, name, meaning);
            if (!_metrics.TryGetValue(key, out var samples))
            {
                samples = new MetricSamples();
                _metrics[key] = samples;
            }

            return samples;
        }
    }
}
