using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.PlayBack.Queues;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class LocalOnlyQueueTests
    {
        [Fact]
        public void LocalQueueIsNotARemoteSession()
        {
            var queue = new LocalOnlyQueue();

            Assert.False(queue.IsRemoteSession);
        }

        [Fact]
        public void LocalQueueAlwaysOwnsPlayBack()
        {
            var queue = new LocalOnlyQueue();

            Assert.True(queue.OwnsPlayBack);
        }

        [Fact]
        public void LocalQueueHasNoRemoteSnapshot()
        {
            var queue = new LocalOnlyQueue();

            Assert.Null(queue.Snapshot);
        }

        [Fact]
        public void LocalQueueKeepsTheSameDeviceIdForItsLifetime()
        {
            var queue = new LocalOnlyQueue();

            Assert.Equal(queue.DeviceId, queue.DeviceId);
        }

        [Fact]
        public void EachLocalQueueHasItsOwnDeviceId()
        {
            var first = new LocalOnlyQueue();
            var second = new LocalOnlyQueue();

            Assert.NotEqual(first.DeviceId, second.DeviceId);
        }

        [Fact]
        public async Task RestoreRejectsBecauseThereIsNoRemoteQueueToRestore()
        {
            await using var queue = new LocalOnlyQueue();

            var error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => queue.RestoreAsync(TestContext.Current.CancellationToken));

            Assert.Equal("Local playback has no remote queue to restore.", error.Message);
        }

        [Fact]
        public async Task ReloadRejectsBecauseThereIsNoRemoteQueueToReload()
        {
            await using var queue = new LocalOnlyQueue();

            var error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => queue.ReloadAsync(TestContext.Current.CancellationToken));

            Assert.Equal("Local playback has no remote queue to reload.", error.Message);
        }

        [Fact]
        public async Task ExecuteReportsNoRemoteDelivery()
        {
            await using var queue = new LocalOnlyQueue();

            var delivered = await queue.ExecuteAsync(
                new ClearPlayBackOperation(),
                TestContext.Current.CancellationToken);

            Assert.False(delivered);
        }

        [Fact]
        public async Task CheckpointReportsNoRemoteDelivery()
        {
            await using var queue = new LocalOnlyQueue();

            var saved = await queue.CheckpointAsync(
                Guid.Parse("22000000-0000-0000-0000-000000000001"),
                positionSeconds: 42,
                isPlaying: true,
                TestContext.Current.CancellationToken);

            Assert.False(saved);
        }

        [Fact]
        public async Task StartPollingCompletesWithoutPolling()
        {
            await using var queue = new LocalOnlyQueue();

            await queue.StartPollingAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task DisposeCompletesWithoutResources()
        {
            var queue = new LocalOnlyQueue();

            await queue.DisposeAsync();
        }
    }
}
