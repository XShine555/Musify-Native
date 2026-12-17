using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.PlayBack.RemoteQueueSnapshots;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.PlayBack.Queues;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class RemoteQueuePresenceTests
    {
        static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task AQueueSnapshotFromTheHubIsPublishedWithoutARequest()
        {
            var rig = new QueueRig();
            var published = new List<long>();
            rig.Remote.SnapshotChanged += snapshot => published.Add(snapshot.Version);

            rig.Presence.RaiseQueueSnapshot(Create(3, rig.Remote.DeviceId));

            Assert.Equal([3L], published);
            Assert.Equal(3, rig.Remote.Snapshot?.Version);
            Assert.Equal(0, rig.Requests);
            await rig.DisposeAsync();
        }

        [Fact]
        public async Task AnOlderQueueSnapshotFromTheHubIsIgnored()
        {
            var rig = new QueueRig();
            rig.Presence.RaiseQueueSnapshot(Create(5, rig.Remote.DeviceId));

            rig.Presence.RaiseQueueSnapshot(Create(4, rig.Remote.DeviceId));

            Assert.Equal(5, rig.Remote.Snapshot?.Version);
            await rig.DisposeAsync();
        }

        [Fact]
        public async Task ANewerQueueVersionReloadsTheQueueBeforeThePollingInterval()
        {
            var rig = new QueueRig();
            rig.Presence.SetConnected(isConnected: true);
            rig.Presence.RaiseQueueSnapshot(Create(1, rig.Remote.DeviceId));
            var reloaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            rig.Remote.SnapshotChanged += snapshot => reloaded.TrySetResult();
            using var cancellation = new CancellationTokenSource();

            var polling = rig.Remote.StartPollingAsync(TimeSpan.FromHours(1), cancellation.Token);
            rig.Presence.RaiseQueueChanged(2);
            await reloaded.Task.WaitAsync(_timeout, TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            await polling.WaitAsync(_timeout, TestContext.Current.CancellationToken);

            Assert.Equal(1, rig.Requests);
            Assert.Equal(2, rig.Remote.Snapshot?.Version);
            await rig.DisposeAsync();
        }

        [Fact]
        public async Task ALostConnectionReloadsTheQueueAndReportsTheChange()
        {
            var rig = new QueueRig();
            rig.Presence.SetConnected(isConnected: true);
            var changes = 0;
            rig.Remote.ConnectionChanged += () => changes++;
            using var cancellation = new CancellationTokenSource();

            var polling = rig.Remote.StartPollingAsync(TimeSpan.FromHours(1), cancellation.Token);
            rig.Presence.SetConnected(isConnected: false);
            await rig.Reloaded.Task.WaitAsync(_timeout, TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            await polling.WaitAsync(_timeout, TestContext.Current.CancellationToken);

            Assert.Equal(1, changes);
            Assert.False(rig.Remote.IsConnected);
            await rig.DisposeAsync();
        }

        sealed class QueueRig : IAsyncDisposable
        {
            readonly HttpClient _http;

            int _requests;

            public QueueRig()
            {
                _http = new HttpClient(new RemoteQueueHandler
                {
                    Handle = (_, _, _) =>
                    {
                        var count = Interlocked.Increment(ref _requests);
                        Reloaded.TrySetResult();

                        return Task.FromResult(Respond(Create(count + 1, Guid.Empty)));
                    }
                });
                Remote = new RemoteQueueClient(
                    _http,
                    new Musify.Native.Core.Api.Http.MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                    new TestAuthentication(new AuthenticatedUser("owner", "Owner")),
                    TestDevice.Create(),
                    Presence,
                    NullLogger<RemoteQueueClient>.Instance);
            }

            public FakePlayBackPresence Presence { get; } = new FakePlayBackPresence();

            public RemoteQueueClient Remote { get; }

            public TaskCompletionSource Reloaded { get; } =
                new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            public int Requests => Volatile.Read(ref _requests);

            public async ValueTask DisposeAsync()
            {
                await Remote.DisposeAsync();
                _http.Dispose();
            }
        }
    }
}
