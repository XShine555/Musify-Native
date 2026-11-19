using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    /// <summary>
    /// Listen tracking through the coordinator. Listen progress is an authenticated request, so these tests run signed in.
    /// Exact listened seconds depend on wall-clock time, so the tests assert which listen is reported and when nothing is
    /// reported, not the precise duration.
    /// </summary>
    public sealed class PlaybackCoordinatorListenTests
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
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: "Completed", duration: 200));

            rig.Playback.Advance(2);
            await rig.Coordinator.FlushListenProgressAsync();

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
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: "Completed", duration: 200));

            rig.Playback.Advance(2);
            await rig.Coordinator.FlushListenProgressAsync();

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
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: "Completed", duration: 200));

            await rig.Coordinator.TogglePlaybackAsync();
            rig.Playback.Advance(5);
            await rig.Coordinator.FlushListenProgressAsync();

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
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: "Completed", duration: 200));

            await rig.Coordinator.SeekAsync(50, cancellationToken: TestContext.Current.CancellationToken);
            await rig.Coordinator.FlushListenProgressAsync();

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
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: "Completed", duration: 200));
            rig.Playback.Advance(2);

            await rig.Coordinator.ResetPrivateStateAsync();
            await rig.Coordinator.FlushListenProgressAsync();

            Assert.Empty(server.ListenProgress);
        }
    }
}
