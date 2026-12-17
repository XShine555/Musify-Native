using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackHubPresenceTests
    {
        static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task TheDeviceRegistersAndBecomesConnectedWhenPresenceStarts()
        {
            var rig = new PresenceRig();
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            rig.Presence.DevicesChanged += () => changed.TrySetResult();

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await changed.Task.WaitAsync(_timeout, TestContext.Current.CancellationToken);

            var registration = Assert.Single(rig.Connection.Registrations);
            Assert.Equal(rig.Device.Id, registration.DeviceId);
            Assert.Equal("Test desktop", registration.Name);
            Assert.Equal(PlayBackDeviceType.Desktop, registration.Type);
            Assert.True(rig.Presence.IsConnected);

            await rig.StopAsync(running);
        }

        [Fact]
        public async Task TheDeviceUnregistersAndDisconnectsWhenPresenceStops()
        {
            var rig = new PresenceRig();

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            await rig.StopAsync(running);

            Assert.Equal(["Start", "Register", "Unregister", "Stop"], rig.Connection.History);
            Assert.False(rig.Presence.IsConnected);
        }

        [Fact]
        public async Task AHeartbeatIsSentEveryFifteenSeconds()
        {
            var rig = new PresenceRig();

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            await rig.AdvanceUntilCallAsync("Heartbeat", TimeSpan.FromSeconds(15));
            await rig.AdvanceUntilCallAsync("Heartbeat", TimeSpan.FromSeconds(15));
            await rig.StopAsync(running);

            Assert.InRange(rig.Connection.History.Count(call => call == "Heartbeat"), 2, int.MaxValue);
        }

        [Fact]
        public async Task ARejectedHeartbeatRegistersTheDeviceAgain()
        {
            var rig = new PresenceRig();
            rig.Connection.RejectHeartbeats = true;

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            await rig.AdvanceUntilCallAsync("Heartbeat", TimeSpan.FromSeconds(15));
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            await rig.StopAsync(running);

            Assert.Equal(2, rig.Connection.Registrations.Count);
        }

        [Fact]
        public async Task TheDeviceRegistersAgainAfterTheConnectionReconnects()
        {
            var rig = new PresenceRig();

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            rig.Connection.RaiseReconnecting();
            Assert.False(rig.Presence.IsConnected);
            rig.Connection.RaiseReconnected();
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            Assert.True(rig.Presence.IsConnected);
            await rig.StopAsync(running);

            Assert.Equal(2, rig.Connection.Registrations.Count);
        }

        [Fact]
        public async Task ConnectionChangesAreReported()
        {
            var rig = new PresenceRig();
            var states = new List<bool>();
            rig.Presence.ConnectionChanged += () => states.Add(rig.Presence.IsConnected);

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            rig.Connection.RaiseReconnecting();
            rig.Connection.RaiseReconnected();
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            await rig.StopAsync(running);

            Assert.Equal([true, false, true, false], states);
        }

        [Fact]
        public async Task AFailedStartIsLoggedAndRetriedAfterAPause()
        {
            var rig = new PresenceRig();
            rig.Connection.StartFailures = 1;

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.Connection.WaitForCallAsync("Start", TestContext.Current.CancellationToken);
            await rig.AdvanceUntilCallAsync("Register", TimeSpan.FromSeconds(5));
            await rig.StopAsync(running);

            var warning = Assert.Single(rig.Logger.Entries, entry => entry.Level == LogLevel.Warning);
            Assert.IsType<HttpRequestException>(warning.Exception);
            Assert.Contains(rig.Device.Id.ToString(), warning.Message);
            Assert.Equal(2, rig.Connection.History.Count(call => call == "Start"));
        }

        [Fact]
        public async Task AClosedConnectionIsStartedAgain()
        {
            var rig = new PresenceRig();

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            rig.Connection.RaiseClosed(new IOException("The server went away."));
            await rig.AdvanceUntilCallAsync("Register", TimeSpan.FromSeconds(5));
            await rig.StopAsync(running);

            Assert.Equal(2, rig.Connection.History.Count(call => call == "Start"));
            Assert.Contains(rig.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Exception is IOException);
        }

        [Fact]
        public async Task ASignedOutUserDoesNotConnect()
        {
            var rig = new PresenceRig();
            rig.Authentication.SetUser(null);

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.AdvanceAsync(TimeSpan.FromSeconds(5));
            await rig.StopAsync(running);

            Assert.Empty(rig.Connection.History);
            Assert.False(rig.Presence.IsConnected);
        }

        [Fact]
        public async Task ASignInAfterWaitingConnectsOnTheNextAttempt()
        {
            var rig = new PresenceRig();
            rig.Authentication.SetUser(null);

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.AdvanceAsync(TimeSpan.FromSeconds(5));
            rig.Authentication.SetUser(new AuthenticatedUser("owner", "Owner"));
            await rig.AdvanceUntilCallAsync("Register", TimeSpan.FromSeconds(5));
            await rig.StopAsync(running);

            Assert.Contains("Start", rig.Connection.History);
        }

        [Fact]
        public async Task AChangedUserReconnectsWithANewToken()
        {
            var rig = new PresenceRig();

            var running = rig.Presence.RunAsync(rig.Cancellation.Token);
            await rig.Connection.WaitForCallAsync("Register", TestContext.Current.CancellationToken);
            rig.Authentication.SetUser(new AuthenticatedUser("other", "Other"));
            await rig.AdvanceUntilCallAsync("Register", TimeSpan.FromSeconds(5));
            await rig.StopAsync(running);

            Assert.Equal(2, rig.Connection.History.Count(call => call == "Start"));
            Assert.Contains("Unregister", rig.Connection.History);
        }

        [Fact]
        public void QueueEventsFromTheHubAreForwarded()
        {
            var rig = new PresenceRig();
            var versions = new List<long>();
            var snapshots = new List<PlayBackSnapshot>();
            var devicesChanges = 0;
            rig.Presence.QueueChanged += versions.Add;
            rig.Presence.QueueSnapshotReceived += snapshots.Add;
            rig.Presence.DevicesChanged += () => devicesChanges++;
            var snapshot = RemoteQueueSnapshots.Create(4, rig.Device.Id);

            rig.Connection.RaiseQueueChanged(7);
            rig.Connection.RaiseQueueSnapshot(snapshot);
            rig.Connection.RaiseDevicesChanged();

            Assert.Equal([7L], versions);
            Assert.Same(snapshot, Assert.Single(snapshots));
            Assert.Equal(1, devicesChanges);
        }

        sealed class PresenceRig
        {
            public PresenceRig()
            {
                Device = TestDevice.Create();
                Authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
                Presence = new PlayBackHubPresence(Connection, Authentication, Device, Clock, Logger);
            }

            public PlayBackDeviceIdentity Device { get; }

            public FakePlayBackHubConnection Connection { get; } = new FakePlayBackHubConnection();

            public TestAuthentication Authentication { get; }

            public FakeTimeProvider Clock { get; } = TestClock.Create();

            public RecordingLogger<PlayBackHubPresence> Logger { get; } = new RecordingLogger<PlayBackHubPresence>();

            public PlayBackHubPresence Presence { get; }

            public CancellationTokenSource Cancellation { get; } = new CancellationTokenSource();

            public async Task StopAsync(Task running)
            {
                await Cancellation.CancelAsync();
                await running.WaitAsync(_timeout, TestContext.Current.CancellationToken);
            }

            // The presence creates its timer after a call returns, so advance until the awaited call shows up.
            public async Task AdvanceUntilCallAsync(string call, TimeSpan step)
            {
                var wait = Connection.WaitForCallAsync(call, TestContext.Current.CancellationToken);

                while (!wait.IsCompleted)
                {
                    Clock.Advance(step);
                    await Task.Yield();
                }

                await wait;
            }

            public async Task AdvanceAsync(TimeSpan step)
            {
                for (var iteration = 0; iteration < 20; iteration++)
                {
                    Clock.Advance(step);
                    await Task.Yield();
                }
            }
        }
    }
}
