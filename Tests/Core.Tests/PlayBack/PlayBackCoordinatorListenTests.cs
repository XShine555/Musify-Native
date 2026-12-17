using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorListenTests
    {
        static readonly Guid _listenId = Guid.Parse("11000000-0000-0000-0000-00000000000a");

        [Fact]
        public async Task ObservedAudioIsReportedAgainstTheStreamsListenId()
        {
            var server = new LibraryServer { ListenId = _listenId };
            await using var rig = CoordinatorRig.Create(
                server: server,
                signedIn: true,
                queueHandler: null,
                dispatcher: null);
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200), TestContext.Current.CancellationToken);

            rig.Time.Advance(TimeSpan.FromSeconds(2));
            rig.PlayBack.Advance(2);
            await rig.Coordinator.FlushListenProgressAsync(TestContext.Current.CancellationToken);

            var (listenId, seconds) = Assert.Single(server.ListenProgress);
            Assert.Equal(_listenId, listenId);
            Assert.True(seconds > 0 && seconds <= 2, $"Expected a positive value up to 2 seconds, got {seconds}.");
        }

        [Fact]
        public async Task NothingIsReportedWhenTheStreamHasNoListenId()
        {
            var server = new LibraryServer { ListenId = null };
            await using var rig = CoordinatorRig.Create(
                server: server,
                signedIn: true,
                queueHandler: null,
                dispatcher: null);
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200), TestContext.Current.CancellationToken);

            rig.Time.Advance(TimeSpan.FromSeconds(2));
            rig.PlayBack.Advance(2);
            await rig.Coordinator.FlushListenProgressAsync(TestContext.Current.CancellationToken);

            Assert.Empty(server.ListenProgress);
        }

        [Fact]
        public async Task PausedTimeIsNotReported()
        {
            var server = new LibraryServer { ListenId = _listenId };
            await using var rig = CoordinatorRig.Create(
                server: server,
                signedIn: true,
                queueHandler: null,
                dispatcher: null);
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200), TestContext.Current.CancellationToken);

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);
            rig.Time.Advance(TimeSpan.FromSeconds(5));
            rig.PlayBack.Advance(5);
            await rig.Coordinator.FlushListenProgressAsync(TestContext.Current.CancellationToken);

            Assert.Empty(server.ListenProgress);
        }

        [Fact]
        public async Task SeekingRestartsContinuityWithoutCountingTheJump()
        {
            var server = new LibraryServer { ListenId = _listenId };
            await using var rig = CoordinatorRig.Create(
                server: server,
                signedIn: true,
                queueHandler: null,
                dispatcher: null);
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200), TestContext.Current.CancellationToken);

            await rig.Coordinator.SeekAsync(50, cancellationToken: TestContext.Current.CancellationToken);
            await rig.Coordinator.FlushListenProgressAsync(TestContext.Current.CancellationToken);

            Assert.Empty(server.ListenProgress);
        }

        [Fact]
        public async Task ResettingPrivateStateDropsTheListenSession()
        {
            var server = new LibraryServer { ListenId = _listenId };
            await using var rig = CoordinatorRig.Create(
                server: server,
                signedIn: true,
                queueHandler: null,
                dispatcher: null);
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200), TestContext.Current.CancellationToken);
            rig.Time.Advance(TimeSpan.FromSeconds(2));
            rig.PlayBack.Advance(2);

            await rig.Coordinator.ResetPrivateStateAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.FlushListenProgressAsync(TestContext.Current.CancellationToken);

            Assert.Empty(server.ListenProgress);
        }
    }
}
