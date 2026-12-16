using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.Core.Tests.Services.Background
{
    public sealed class BackgroundWorkTests
    {
        static readonly TimeSpan _waitTimeout = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task DisposeCancelsRunningWorkAndWaitsForItToStop()
        {
            var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stopped = false;

            background.Run(async token =>
            {
                started.SetResult();
                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                finally
                {
                    stopped = true;
                }
            }, "Wait for shutdown");
            await started.Task.WaitAsync(_waitTimeout, TestContext.Current.CancellationToken);

            await background.DisposeAsync();

            Assert.True(stopped);
        }

        [Fact]
        public async Task DisposeWaitsForARunThatIsStillStarting()
        {
            var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            Task? disposal = null;
            var stopped = false;

            // The work disposes the service from inside Run, before Run has registered the work's task.
            background.Run(async token =>
            {
                disposal = background.DisposeAsync().AsTask();
                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                finally
                {
                    stopped = true;
                }
            }, "Dispose while starting");

            Assert.NotNull(disposal);
            await disposal.WaitAsync(_waitTimeout, TestContext.Current.CancellationToken);

            Assert.True(stopped);
        }

        [Fact]
        public async Task RunAfterDisposeIsSkipped()
        {
            var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            await background.DisposeAsync();
            var ran = false;

            background.Run(_ =>
            {
                ran = true;
                return Task.CompletedTask;
            }, "Late work");

            Assert.False(ran);
        }

        [Fact]
        public async Task FailureIsReportedWithItsOperationName()
        {
            await using var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            var reported = new TaskCompletionSource<BackgroundFailure>(TaskCreationOptions.RunContinuationsAsynchronously);
            background.Failed += failure => reported.SetResult(failure);

            background.Run(_ => throw new InvalidOperationException("Broken."), "Broken operation");

            var failure = await reported.Task.WaitAsync(_waitTimeout, TestContext.Current.CancellationToken);
            Assert.Equal("Broken operation", failure.Operation);
            Assert.IsType<InvalidOperationException>(failure.Exception);
        }

        [Fact]
        public async Task CancellationDuringShutdownIsNotAFailure()
        {
            var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var failures = new List<BackgroundFailure>();
            background.Failed += failures.Add;

            background.Run(async token =>
            {
                started.SetResult();
                await Task.Delay(Timeout.Infinite, token);
            }, "Cancelled operation");
            await started.Task.WaitAsync(_waitTimeout, TestContext.Current.CancellationToken);

            await background.DisposeAsync();

            Assert.Empty(failures);
        }
    }
}
