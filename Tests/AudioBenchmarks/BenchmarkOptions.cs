using System;
using System.Globalization;
using System.IO;

namespace Musify.Native.AudioBenchmarks
{
    sealed record BenchmarkOptions(string OutputDirectory, int IterationCount, int SequenceCount, int TrackCount, bool IncludeAudible, bool AudibleOnly, Uri? ExternalStreamUri)
    {
        const int DefaultIterationCount = 10;

        const int DefaultSequenceCount = 3;

        const int DefaultTrackCount = 5;

        public static BenchmarkOptions Parse(string[] args, Func<string> defaultOutputDirectory)
        {
            string? outputDirectory = null;
            var iterationCount = DefaultIterationCount;
            var sequenceCount = DefaultSequenceCount;
            var trackCount = DefaultTrackCount;
            var includeAudible = false;
            var audibleOnly = false;
            Uri? externalStreamUri = null;

            for (var index = 0; index < args.Length; index++)
            {
                var hasValue = index + 1 < args.Length;
                if (args[index] == "--output" && hasValue)
                    outputDirectory = Path.GetFullPath(args[++index]);
                else if (args[index] == "--iterations" && hasValue)
                    iterationCount = int.Parse(args[++index], CultureInfo.InvariantCulture);
                else if (args[index] == "--sequences" && hasValue)
                    sequenceCount = int.Parse(args[++index], CultureInfo.InvariantCulture);
                else if (args[index] == "--tracks" && hasValue)
                    trackCount = int.Parse(args[++index], CultureInfo.InvariantCulture);
                else if (args[index] == "--audible-only")
                    includeAudible = audibleOnly = true;
                else if (args[index] == "--audible")
                    includeAudible = true;
                else if (args[index] == "--url" && hasValue)
                    externalStreamUri = new Uri(args[++index]);
                else
                    throw new ArgumentException($"Unknown or incomplete argument '{args[index]}'.");
            }

            if (iterationCount < 1 || sequenceCount < 1 || trackCount < 1)
                throw new ArgumentException("--iterations, --sequences and --tracks must be at least 1.");

            return new BenchmarkOptions(outputDirectory ?? defaultOutputDirectory(), iterationCount, sequenceCount, trackCount, includeAudible, audibleOnly, externalStreamUri);
        }
    }
}
