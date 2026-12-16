using Microsoft.Extensions.Logging;
using Musify.Native.Core.Shared;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Shared
{
    public sealed class EventTaskTests
    {
        [Fact]
        public void FailureIsLoggedWithItsOperationAndException()
        {
            var logger = new RecordingLogger<EventTaskTests>();
            var failure = new InvalidOperationException("cleanup failed");

            // The work is already faulted, so it is observed before Run returns.
            EventTask.Run(() => Task.FromException(failure), logger, "Window cleanup");

            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.Same(failure, entry.Exception);
            Assert.Contains("Window cleanup", entry.Message);
        }

        [Fact]
        public void FailureIsPassedToTheReporter()
        {
            var failure = new InvalidOperationException("animation failed");
            var reported = new List<Exception>();

            EventTask.Run(() => Task.FromException(failure), reported.Add);

            Assert.Same(failure, Assert.Single(reported));
        }

        [Fact]
        public void SuccessfulWorkReportsNothing()
        {
            var logger = new RecordingLogger<EventTaskTests>();

            EventTask.Run(() => Task.CompletedTask, logger, "Window cleanup");

            Assert.Empty(logger.Entries);
        }
    }
}
