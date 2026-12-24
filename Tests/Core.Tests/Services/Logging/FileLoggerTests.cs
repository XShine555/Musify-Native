using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Logging;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Services.Logging
{
    public sealed class FileLoggerTests : IDisposable
    {
        readonly string _directory = Path.Combine(Path.GetTempPath(), $"musify-log-{Guid.NewGuid():N}");

        string LogPath => Path.Combine(_directory, "musify.log");

        [Fact]
        public void WarningsAreWrittenWithTheirExceptionAndDebugDetailIsNot()
        {
            using (var provider = CreateProvider(maximumBytes: 10_000))
            {
                var logger = provider.CreateLogger("PlayBack");
                logger.LogDebug("Hidden detail");
                logger.LogWarning(new InvalidOperationException("No audio"), "The track {TrackId} failed.", 7);
            }

            var text = File.ReadAllText(LogPath);
            Assert.StartsWith("2026-06-15 12:00:00.000Z [Warning] PlayBack: The track 7 failed.", text, StringComparison.Ordinal);
            Assert.Contains("InvalidOperationException: No audio", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Hidden detail", text, StringComparison.Ordinal);
        }

        [Fact]
        public void AFullFileIsKeptAsThePreviousOne()
        {
            using (var provider = CreateProvider(maximumBytes: 10))
            {
                var logger = provider.CreateLogger("Shell");
                logger.LogInformation("First entry");
                logger.LogInformation("Second entry");
            }

            Assert.Contains("First entry", File.ReadAllText(LogFile.PreviousPathOf(LogPath)), StringComparison.Ordinal);
            Assert.Contains("Second entry", File.ReadAllText(LogPath), StringComparison.Ordinal);
        }

        public void Dispose()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        FileLoggerProvider CreateProvider(long maximumBytes) =>
            new FileLoggerProvider(new LogFile(LogPath, maximumBytes), TestClock.Create());
    }
}
