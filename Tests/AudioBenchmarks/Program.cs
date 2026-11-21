using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;

namespace Musify.Native.AudioBenchmarks
{
    static class Program
    {
        static int _exitCode;

        [STAThread]
        static int Main(string[] args)
        {
            var options = BenchmarkOptions.Parse(args, DefaultOutputDirectory);

            // A real platform dispatcher, so the adapter's timer and event posts behave as they do in the app.
            AppBuilder.Configure<BenchmarkApplication>()
                .UsePlatformDetect()
                .SetupWithoutStarting();

            using var finished = new CancellationTokenSource();
            var benchmark = Task.Run(async () =>
            {
                try
                {
                    await RunAsync(options, CancellationToken.None);
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine(exception);
                    _exitCode = 1;
                }
                finally
                {
                    await finished.CancelAsync();

                    // The loop only notices the cancellation when something wakes it, and no timer is left running.
                    Dispatcher.UIThread.Post(() => { });
                }
            });

            Dispatcher.UIThread.MainLoop(finished.Token);

            return benchmark.IsCompletedSuccessfully ? _exitCode : 1;
        }

        static async Task RunAsync(BenchmarkOptions options, CancellationToken cancellationToken)
        {
            await using var server = new WavTestServer();
            server.Start();

            var streamUri = options.ExternalStreamUri ?? server.StreamUri;
            var streamDescription = options.ExternalStreamUri == null
                ? "local silent WAV over HTTP"
                : $"external stream {options.ExternalStreamUri.Host}";

            var metrics = new MetricCollector();
            if (!options.AudibleOnly)
            {
                Console.WriteLine("Measuring the desktop adapter...");
                var adapterSuite = new AdapterBenchmarkSuite(metrics, streamUri, options.IterationCount);
                await adapterSuite.RunAsync(cancellationToken);

                Console.WriteLine("Measuring consecutive tracks on one engine...");
                await adapterSuite.RunSequencesAsync(options.SequenceCount, options.TrackCount, cancellationToken);

            }

            if (options.IncludeAudible)
            {
                Console.WriteLine("Measuring audible output (plays a tone)...");
                await new AudibleBenchmarkSuite(metrics, server.ToneUri, options.IterationCount).RunAsync(cancellationToken);
            }

            if (!options.AudibleOnly)
            {
                Console.WriteLine("Measuring raw libvlc...");
                await new RawLibVlcBenchmarkSuite(metrics, streamUri, options.IterationCount).RunAsync(cancellationToken);
            }

            var report = new BenchmarkReport(
                DateTimeOffset.Now,
                $"{RuntimeInformation.OSDescription} / {Environment.ProcessorCount} cores",
                streamDescription,
                options.IterationCount,
                metrics.Build());

            Directory.CreateDirectory(options.OutputDirectory);
            var jsonPath = Path.Combine(options.OutputDirectory, "audio-benchmarks.json");
            var htmlPath = Path.Combine(options.OutputDirectory, "audio-benchmarks.html");
            await JsonReportWriter.WriteAsync(report, jsonPath, cancellationToken);
            await HtmlReportWriter.WriteAsync(report, htmlPath, cancellationToken);

            ConsoleReportWriter.Write(report);
            Console.WriteLine();
            Console.WriteLine($"Report: {htmlPath}");
            Console.WriteLine($"Data:   {jsonPath}");
        }

        static string DefaultOutputDirectory()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
                 directory != null;
                 directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Native.slnx")) && directory.Parent != null)
                    return Path.Combine(directory.Parent.FullName, ".artifacts", "audio-benchmarks");
            }

            throw new DirectoryNotFoundException("Could not locate Native.slnx from the benchmark directory.");
        }
    }
}
