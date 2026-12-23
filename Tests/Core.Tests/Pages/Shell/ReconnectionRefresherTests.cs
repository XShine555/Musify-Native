using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class ReconnectionRefresherTests
    {
        const int MaximumSpins = 20000;

        [Fact]
        public async Task ReturningOnlineRefreshesTheSessionOnce()
        {
            await using var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            var connectivity = new ApiConnectivity();
            var time = new FakeTimeProvider();
            var probe = new FakeProbe(connectivity);
            var refresh = new FakeRefresh();
            _ = new ReconnectionRefresher(
                connectivity,
                probe,
                refresh,
                background,
                new ImmediateUiDispatcher(),
                time,
                NullLogger<ReconnectionRefresher>.Instance);

            connectivity.ReportUnreachable();
            await AdvanceUntilAsync(time, () => refresh.Gate.Task.IsCompleted);
            await refresh.Gate.Task.WaitAsync(TestContext.Current.CancellationToken);

            Assert.Equal(1, refresh.Calls);
            Assert.True(probe.Calls >= 1);
        }

        [Fact]
        public async Task ReturningOnlineRefreshesThroughTheDispatcher()
        {
            await using var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            var connectivity = new ApiConnectivity();
            var dispatcher = new QueuedDispatcher();
            var refresh = new FakeRefresh();
            _ = new ReconnectionRefresher(
                connectivity,
                new FakeProbe(connectivity) { IsReachable = false },
                refresh,
                background,
                dispatcher,
                new FakeTimeProvider(),
                NullLogger<ReconnectionRefresher>.Instance);

            connectivity.ReportUnreachable();
            connectivity.ReportReachable();
            Assert.Equal(0, refresh.Calls);

            dispatcher.RunPending();

            Assert.Equal(1, refresh.Calls);
        }

        [Fact]
        public async Task AFailedProbeKeepsProbingWithoutRefreshing()
        {
            await using var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            var connectivity = new ApiConnectivity();
            var time = new FakeTimeProvider();
            var probe = new FakeProbe(connectivity) { IsReachable = false };
            var refresh = new FakeRefresh();
            _ = new ReconnectionRefresher(
                connectivity,
                probe,
                refresh,
                background,
                new ImmediateUiDispatcher(),
                time,
                NullLogger<ReconnectionRefresher>.Instance);

            connectivity.ReportUnreachable();
            await AdvanceUntilAsync(time, () => probe.Calls >= 2);

            Assert.Equal(0, refresh.Calls);
            Assert.True(connectivity.IsOffline);
        }

        static async Task AdvanceUntilAsync(FakeTimeProvider time, Func<bool> condition)
        {
            for (var spin = 0; spin < MaximumSpins && !condition(); spin++)
            {
                time.Advance(TimeSpan.FromSeconds(20));
                await Task.Yield();
            }

            Assert.True(condition());
        }

        sealed class FakeProbe(ApiConnectivity connectivity) : IConnectivityProbe
        {
            int _calls;

            public bool IsReachable { get; init; } = true;

            public int Calls => Volatile.Read(ref _calls);

            public Task ProbeAsync(CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref _calls);
                if (!IsReachable)
                    throw new HttpRequestException("offline");

                connectivity.ReportReachable();

                return Task.CompletedTask;
            }
        }

        sealed class FakeRefresh : Musify.Native.Core.Pages.Shell.ISessionRefresh
        {
            int _calls;

            public TaskCompletionSource Gate { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            public int Calls => Volatile.Read(ref _calls);

            public Task RefreshAsync(CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref _calls);
                Gate.TrySetResult();

                return Task.CompletedTask;
            }
        }
    }
}
