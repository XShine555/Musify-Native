using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Musify.Native.AudioBenchmarks
{
    static class JsonReportWriter
    {
        static readonly JsonSerializerOptions _options = new() { WriteIndented = true };

        public static async Task WriteAsync(BenchmarkReport report, string path, CancellationToken cancellationToken)
        {
            await using var stream = File.Create(path);
            await JsonSerializer.SerializeAsync(stream, report, _options, cancellationToken);
        }
    }
}
