using System;
using System.Globalization;
using System.Linq;

namespace Musify.Native.AudioBenchmarks
{
    static class ConsoleReportWriter
    {
        public static void Write(BenchmarkReport report)
        {
            Console.WriteLine();
            Console.WriteLine($"Audio benchmarks - {report.StreamDescription} - {report.IterationCount} iterations");
            Console.WriteLine("All values in milliseconds. Under 100 ms feels instant, over 250 ms feels laggy.");

            foreach (var group in report.Metrics.GroupBy(metric => metric.Group))
            {
                Console.WriteLine();
                Console.WriteLine($"== {group.Key}");
                Console.WriteLine($"{"Metric",-52} {"n",3} {"min",8} {"median",8} {"mean",8} {"p95",8} {"max",8} {"timeouts",8}");
                foreach (var metric in group)
                {
                    var statistics = metric.Statistics;
                    Console.WriteLine(
                        $"{metric.Name,-52} {statistics.Count,3} {Format(statistics.MinMilliseconds),8} " +
                        $"{Format(statistics.MedianMilliseconds),8} {Format(statistics.MeanMilliseconds),8} " +
                        $"{Format(statistics.P95Milliseconds),8} {Format(statistics.MaxMilliseconds),8} {metric.TimeoutCount,8}");
                }
            }
        }

        static string Format(double milliseconds)
            => milliseconds.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
