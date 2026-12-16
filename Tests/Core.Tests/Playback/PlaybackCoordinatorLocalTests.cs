using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Playback
{
    public sealed class PlaybackCoordinatorLocalTests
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

            var uri = Assert.Single(rig.Playback.PlayedUris);
            Assert.StartsWith("https://media.test/manifest.m3u8?t=ticket-", uri.AbsoluteUri, StringComparison.Ordinal);
            Assert.Equal(track, rig.Coordinator.CurrentTrack);
            Assert.Same(track, Assert.Single(rig.Coordinator.CurrentQueue));
            Assert.True(rig.Coordinator.IsPlaying);
        }

        [Fact]
        public async Task AnonymousPlaybackRequestsNoStreamWhenThePublicPolicyRequiresSignIn()
        {
            var server = new LibraryServer { AllowsAnonymousListening = false };
            await using var rig = CoordinatorRig.Create(
                signedIn: false, queueHandler: null, dispatcher: null, server);
            var track = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);

            await rig.Coordinator.PlayTrackAsync(track, TestContext.Current.CancellationToken);

            Assert.Empty(rig.Playback.PlayedUris);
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

            Assert.Empty(rig.Playback.PlayedUris);
            Assert.Null(rig.Coordinator.CurrentTrack);
            Assert.DoesNotContain(
                rig.Server.Requests,
                request => request.Path.EndsWith("/stream", StringComparison.Ordinal));
        }

        [Fact]
        public async Task SignedInPlayQueuesPlayableRowsFromTheSourceAndStartsTheChosenOne()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var first = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            var pending = CoordinatorHarness.Row(2, status: TrackAudioStatus.Pending, duration: 200);
            var third = CoordinatorHarness.Row(3, status: TrackAudioStatus.Completed, duration: 200);
            rig.Harness.Sources.Add(new[] { first, pending, third });

            await rig.Coordinator.PlayTrackAsync(third, TestContext.Current.CancellationToken);

            Assert.Equal(new[] { first.Id, third.Id }, rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
            Assert.Same(third, rig.Coordinator.CurrentTrack);
            Assert.Single(rig.Playback.PlayedUris);
        }

        [Fact]
        public async Task SignedInPlayWithoutAMatchingSourceQueuesOnlyTheTrack()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var lone = CoordinatorHarness.Row(4, status: TrackAudioStatus.Completed, duration: 200);
            rig.Harness.Sources.Add(new[] { CoordinatorHarness.Row(5, status: TrackAudioStatus.Completed, duration: 200) });

            await rig.Coordinator.PlayTrackAsync(lone, TestContext.Current.CancellationToken);

            Assert.Same(lone, Assert.Single(rig.Coordinator.CurrentQueue));
            Assert.Single(rig.Coordinator.Queue);
        }

        [Fact]
        public async Task NextStopsAtTheEndOfTheQueueUnlessRepeating()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var first = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            var second = CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200);
            await rig.Coordinator.PlayTracksAsync([first, second], TestContext.Current.CancellationToken);
            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.Same(second, rig.Coordinator.CurrentTrack);

            var stopsBefore = rig.Playback.StopCalls;
            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.Equal(stopsBefore + 1, rig.Playback.StopCalls);
            Assert.Same(second, rig.Coordinator.CurrentTrack);
            Assert.False(rig.Coordinator.IsPlaying);
            Assert.Equal(2, rig.Playback.PlayedUris.Count);
        }

        [Fact]
        public async Task RepeatWrapsNextToTheFirstTrack()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var first = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            var second = CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200);
            await rig.Coordinator.PlayTracksAsync([first, second], TestContext.Current.CancellationToken);
            await rig.Coordinator.ToggleRepeatAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.True(rig.Coordinator.IsRepeat);
            Assert.Same(first, rig.Coordinator.CurrentTrack);
            Assert.Equal(3, rig.Playback.PlayedUris.Count);
        }

        [Fact]
        public async Task PreviousClampsAtTheFirstTrackAndRestartsIt()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var first = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            var second = CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200);
            await rig.Coordinator.PlayTracksAsync([first, second], TestContext.Current.CancellationToken);
            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.PlayPreviousAsync(TestContext.Current.CancellationToken);

            Assert.Same(first, rig.Coordinator.CurrentTrack);

            await rig.Coordinator.PlayPreviousAsync(TestContext.Current.CancellationToken);

            Assert.Same(first, rig.Coordinator.CurrentTrack);
            Assert.Equal(4, rig.Playback.PlayedUris.Count);
        }

        [Fact]
        public async Task ShuffleNeverRepeatsTheCurrentTrack()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var tracks = new[]
            {
                CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200),
                CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200),
                CoordinatorHarness.Row(3, status: TrackAudioStatus.Completed, duration: 200)
            };

            await rig.Coordinator.PlayTracksAsync(tracks, TestContext.Current.CancellationToken);
            await rig.Coordinator.ToggleShuffleAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.ToggleRepeatAsync(TestContext.Current.CancellationToken);

            Assert.True(rig.Coordinator.IsShuffle);

            for (var step = 0; step < 20; step++)
            {
                var before = rig.Coordinator.CurrentTrack;
                await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);
                Assert.NotSame(before, rig.Coordinator.CurrentTrack);
            }
        }

        [Fact]
        public async Task ShuffleChoosesAnotherTrackEvenFromTheLastQueuePosition()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var tracks = new[]
            {
                CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200),
                CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200)
            };

            await rig.Coordinator.PlayTracksAsync(tracks, TestContext.Current.CancellationToken);
            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.ToggleShuffleAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.Equal(3, rig.Playback.PlayedUris.Count);
        }

        [Fact]
        public async Task ShuffleVisitsEveryTrackOnceBeforeTheQueueEnds()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var tracks = Enumerable.Range(1, 4)
                .Select(id => CoordinatorHarness.Row(id, status: TrackAudioStatus.Completed, duration: 200))
                .ToArray();
            await rig.Coordinator.PlayTracksAsync(tracks, TestContext.Current.CancellationToken);
            await rig.Coordinator.ToggleShuffleAsync(TestContext.Current.CancellationToken);

            for (var step = 0; step < 3; step++)
                await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.Equal(4, rig.Playback.PlayedUris.Count);
            Assert.Equal(4, rig.Playback.PlayedUris.Distinct().Count());
        }

        [Fact]
        public async Task TogglePauseThenResumeUsesTheEngineAndFlipsPlayingState()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            await rig.Coordinator.PlayTracksAsync([CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200)], TestContext.Current.CancellationToken);
            rig.Playback.Advance(10);

            Assert.True(rig.Coordinator.IsPlaying);

            await rig.Coordinator.TogglePlaybackAsync(TestContext.Current.CancellationToken);

            Assert.False(rig.Coordinator.IsPlaying);
            Assert.Equal("Play", rig.Coordinator.PlaybackActionText);
            Assert.Equal(1, rig.Playback.PauseCalls);

            await rig.Coordinator.TogglePlaybackAsync(TestContext.Current.CancellationToken);

            Assert.True(rig.Coordinator.IsPlaying);
            Assert.Equal("Pause", rig.Coordinator.PlaybackActionText);
            Assert.Equal(1, rig.Playback.ResumeCalls);
            Assert.Single(rig.Playback.PlayedUris);
        }

        [Fact]
        public async Task ToggleAfterStopRestartsTheCurrentTrackFromTheBeginning()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var track = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            await rig.Coordinator.PlayTracksAsync([track], TestContext.Current.CancellationToken);
            rig.Playback.Stop();

            await rig.Coordinator.TogglePlaybackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(2, rig.Playback.PlayedUris.Count);
            Assert.Same(track, rig.Coordinator.CurrentTrack);
        }

        [Fact]
        public async Task TogglePlaybackWithoutACurrentTrackDoesNothing()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);

            await rig.Coordinator.TogglePlaybackAsync(TestContext.Current.CancellationToken);

            Assert.Empty(rig.Playback.PlayedUris);
            Assert.Equal(0, rig.Playback.PauseCalls + rig.Playback.ResumeCalls);
        }

        [Fact]
        public async Task SeekClampsToTheTrackDurationAndIsIgnoredWithoutATrack()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            await rig.Coordinator.SeekAsync(10, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Empty(rig.Playback.Seeks);

            await rig.Coordinator.PlayTracksAsync([CoordinatorHarness.Row(1, duration: 200, status: TrackAudioStatus.Completed)], TestContext.Current.CancellationToken);
            await rig.Coordinator.SeekAsync(999, cancellationToken: TestContext.Current.CancellationToken);
            await rig.Coordinator.SeekAsync(-5, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new double[] { 200, 0 }, rig.Playback.Seeks);
        }

        [Fact]
        public async Task VolumeIsClampedAndForwardedOnlyWhenItChanges()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);

            rig.Coordinator.Volume = 0.5;
            rig.Coordinator.Volume = 0.5;
            rig.Coordinator.Volume = 2;
            rig.Coordinator.Volume = -3;

            Assert.Equal(new double[] { 0.5, 1, 0 }, rig.Playback.Volumes);
            Assert.Equal(0, rig.Coordinator.Volume);
        }
    }
}
