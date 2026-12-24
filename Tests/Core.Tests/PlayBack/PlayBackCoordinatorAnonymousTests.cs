using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorAnonymousTests
    {
        [Fact]
        public async Task AnonymousPlayStreamsOnlyTheChosenTrackWithItsTicket()
        {
            await using var rig = CoordinatorRig.Create(
                signedIn: false,
                queueHandler: null,
                dispatcher: null,
                server: null);
            var track = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);

            await rig.Coordinator.PlayTrackAsync(track, TestContext.Current.CancellationToken);

            var uri = Assert.Single(rig.PlayBack.PlayedUris);
            Assert.StartsWith("https://media.test/manifest.m3u8?t=ticket-", uri.AbsoluteUri, StringComparison.Ordinal);
            Assert.Equal(track, rig.Coordinator.CurrentTrack);
            Assert.Same(track, Assert.Single(rig.Coordinator.Queue));
            Assert.True(rig.Coordinator.IsPlaying);
        }

        [Fact]
        public async Task AnonymousPlayBackRequestsNoStreamWhenThePublicPolicyRequiresSignIn()
        {
            var server = new LibraryServer { AllowsAnonymousListening = false };
            await using var rig = CoordinatorRig.Create(
                signedIn: false, queueHandler: null, dispatcher: null, server);
            var track = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);

            await rig.Coordinator.PlayTrackAsync(track, TestContext.Current.CancellationToken);

            Assert.Empty(rig.PlayBack.PlayedUris);
            Assert.Single(server.Requests, request => request.Path == "/api/config/playback");
            Assert.DoesNotContain(server.Requests, request => request.Path.EndsWith("/stream", StringComparison.Ordinal));
        }

        [Fact]
        public async Task UnplayableRowsAreNotStartedOrRequested()
        {
            await using var rig = CoordinatorRig.Create(
                signedIn: false,
                queueHandler: null,
                dispatcher: null,
                server: null);

            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Processing, duration: 200), TestContext.Current.CancellationToken);

            Assert.Empty(rig.PlayBack.PlayedUris);
            Assert.Null(rig.Coordinator.CurrentTrack);
            Assert.DoesNotContain(
                rig.Server.Requests,
                request => request.Path.EndsWith("/stream", StringComparison.Ordinal));
        }

        [Fact]
        public async Task NextStopsTheOnlyTrackAndPreviousRestartsIt()
        {
            await using var rig = CoordinatorRig.Create(signedIn: false, queueHandler: null, dispatcher: null, server: null);
            var track = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            await rig.PlayAsync(track);

            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.False(rig.Coordinator.IsPlaying);
            Assert.Same(track, rig.Coordinator.CurrentTrack);

            await rig.Coordinator.PlayPreviousAsync(TestContext.Current.CancellationToken);

            Assert.True(rig.Coordinator.IsPlaying);
            Assert.Equal(2, rig.PlayBack.PlayedUris.Count);
        }

        [Fact]
        public async Task TogglePauseThenResumeUsesTheEngineAndFlipsPlayingState()
        {
            await using var rig = CoordinatorRig.Create(signedIn: false, queueHandler: null, dispatcher: null, server: null);
            await rig.PlayAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200));
            rig.PlayBack.Advance(10);

            Assert.True(rig.Coordinator.IsPlaying);

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.False(rig.Coordinator.IsPlaying);
            Assert.Equal("Play", rig.Coordinator.PlayBackActionText);
            Assert.Equal(1, rig.PlayBack.PauseCalls);

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.True(rig.Coordinator.IsPlaying);
            Assert.Equal("Pause", rig.Coordinator.PlayBackActionText);
            Assert.Equal(1, rig.PlayBack.ResumeCalls);
            Assert.Single(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task ToggleAfterStopRestartsTheCurrentTrackFromTheBeginning()
        {
            await using var rig = CoordinatorRig.Create(signedIn: false, queueHandler: null, dispatcher: null, server: null);
            var track = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            await rig.PlayAsync(track);
            rig.PlayBack.Stop();

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(2, rig.PlayBack.PlayedUris.Count);
            Assert.Same(track, rig.Coordinator.CurrentTrack);
        }

        [Fact]
        public async Task TogglePlayBackWithoutACurrentTrackDoesNothing()
        {
            await using var rig = CoordinatorRig.Create(signedIn: false, queueHandler: null, dispatcher: null, server: null);

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Empty(rig.PlayBack.PlayedUris);
            Assert.Equal(0, rig.PlayBack.PauseCalls + rig.PlayBack.ResumeCalls);
        }

        [Fact]
        public async Task SeekClampsToThePreviewAndIsIgnoredWithoutATrack()
        {
            await using var rig = CoordinatorRig.Create(signedIn: false, queueHandler: null, dispatcher: null, server: null);
            await rig.Coordinator.SeekAsync(10, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Empty(rig.PlayBack.Seeks);

            await rig.PlayAsync(CoordinatorHarness.Row(1, duration: 200, status: TrackAudioStatus.Completed));
            await rig.Coordinator.SeekAsync(999, cancellationToken: TestContext.Current.CancellationToken);
            await rig.Coordinator.SeekAsync(-5, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new double[] { 30, 0 }, rig.PlayBack.Seeks);
        }
    }
}
