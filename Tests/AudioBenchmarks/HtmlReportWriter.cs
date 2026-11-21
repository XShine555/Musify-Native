using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Musify.Native.AudioBenchmarks
{
    static class HtmlReportWriter
    {
        const double InstantThresholdMilliseconds = 100;

        const double LaggyThresholdMilliseconds = 250;

        public static async Task WriteAsync(BenchmarkReport report, string path, CancellationToken cancellationToken)
            => await File.WriteAllTextAsync(path, Build(report), cancellationToken);

        static string Build(BenchmarkReport report)
        {
            var html = new StringBuilder();
            html.AppendLine("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">");
            html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            html.AppendLine("<title>Audio benchmarks</title><style>");
            html.AppendLine(Style);
            html.AppendLine("</style></head><body><main>");
            html.AppendLine("<h1>Audio benchmarks</h1>");
            html.AppendLine(CultureInfo.InvariantCulture, $"<p class=\"meta\">{Encode(report.CreatedAt.ToString("u", CultureInfo.InvariantCulture))} - {Encode(report.Machine)} - {Encode(report.StreamDescription)} - {report.IterationCount} iterations</p>");
            html.AppendLine("<p class=\"legend\"><span class=\"dot good\"></span>under 100 ms feels instant <span class=\"dot warn\"></span>100 to 250 ms noticeable <span class=\"dot bad\"></span>over 250 ms laggy. Bar = median, thin line = max.</p>");

            foreach (var group in report.Metrics.GroupBy(metric => metric.Group))
            {
                var scale = Math.Max(group.Max(metric => metric.Statistics.MaxMilliseconds), LaggyThresholdMilliseconds);
                html.AppendLine(CultureInfo.InvariantCulture, $"<section><h2>{Encode(group.Key)}</h2><table>");
                html.AppendLine("<tr><th>Metric</th><th class=\"bar\"></th><th>median</th><th>min</th><th>p95</th><th>max</th><th>n</th></tr>");
                foreach (var metric in group)
                    html.AppendLine(Row(metric, scale));

                html.AppendLine("</table></section>");
            }

            html.AppendLine("</main></body></html>");

            return html.ToString();
        }

        static string Row(BenchmarkMetric metric, double scale)
        {
            var statistics = metric.Statistics;
            var severity = statistics.MedianMilliseconds < InstantThresholdMilliseconds
                ? "good"
                : statistics.MedianMilliseconds < LaggyThresholdMilliseconds ? "warn" : "bad";
            var medianPercent = statistics.MedianMilliseconds / scale * 100;
            var maxPercent = statistics.MaxMilliseconds / scale * 100;
            var timeouts = metric.TimeoutCount > 0 ? $" <span class=\"timeout\">{metric.TimeoutCount} timeouts</span>" : "";

            return string.Create(
                CultureInfo.InvariantCulture,
                $"<tr title=\"{Encode(metric.Meaning)}\"><td>{Encode(metric.Name)}{timeouts}<small>{Encode(metric.Meaning)}</small></td>" +
                $"<td class=\"bar\"><div class=\"track\"><div class=\"fill {severity}\" style=\"width:{medianPercent:0.##}%\"></div>" +
                $"<div class=\"max\" style=\"left:{maxPercent:0.##}%\"></div></div></td>" +
                $"<td class=\"num {severity}\">{statistics.MedianMilliseconds:0.0}</td><td class=\"num\">{statistics.MinMilliseconds:0.0}</td>" +
                $"<td class=\"num\">{statistics.P95Milliseconds:0.0}</td><td class=\"num\">{statistics.MaxMilliseconds:0.0}</td>" +
                $"<td class=\"num\">{statistics.Count}</td></tr>");
        }

        static string Encode(string text)
            => WebUtility.HtmlEncode(text);

        const string Style = """
            :root{--bg:#fff;--fg:#1a1a1a;--muted:#666;--line:#e3e3e3;--track:#eee;--good:#2e9d5b;--warn:#d9902b;--bad:#d64545}
            @media (prefers-color-scheme:dark){:root{--bg:#141414;--fg:#eee;--muted:#9a9a9a;--line:#2a2a2a;--track:#242424}}
            body{margin:0;background:var(--bg);color:var(--fg);font:14px/1.4 system-ui,sans-serif}
            main{max-width:1100px;margin:0 auto;padding:24px 16px}
            h1{margin:0 0 4px}h2{margin:28px 0 8px;font-size:16px}
            .meta,.legend,small{color:var(--muted)}small{display:block;font-size:12px}
            table{width:100%;border-collapse:collapse}th,td{padding:6px 8px;border-bottom:1px solid var(--line);text-align:left;vertical-align:top}
            th{font-weight:500;color:var(--muted);font-size:12px}.num{text-align:right;font-variant-numeric:tabular-nums}
            .bar{width:30%}.track{position:relative;height:10px;background:var(--track);border-radius:5px;margin-top:6px}
            .fill{height:100%;border-radius:5px}.max{position:absolute;top:-2px;bottom:-2px;width:2px;background:var(--fg);opacity:.5}
            .good{background:var(--good)}.warn{background:var(--warn)}.bad{background:var(--bad)}
            td.num.good,td.num.warn,td.num.bad{background:none}td.num.good{color:var(--good)}td.num.warn{color:var(--warn)}td.num.bad{color:var(--bad)}
            .dot{display:inline-block;width:8px;height:8px;border-radius:4px;margin:0 4px 0 12px}.timeout{color:var(--bad);font-size:12px}
            """;
    }
}
