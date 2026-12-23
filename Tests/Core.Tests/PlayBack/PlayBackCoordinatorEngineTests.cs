using System.Net;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorEngineTests
    {
        [Fact]
        public async Task EngineStateDrivesPositionDurationAndTheirText()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            await rig.Coordinator.PlayTracksAsync([CoordinatorHarness.Row(1, duration: 200, status: TrackAudioStatus.Completed)], TestContext.Current.CancellationToken);

            rig.PlayBack.Advance(65);

            Assert.Equal(65, rig.Coordinator.PositionSeconds);
            Assert.Equal(65, rig.Coordinator.SeekPositionSeconds);
            Assert.Equal("1:05", rig.Coordinator.PositionText);
            Assert.Equal("3:20", rig.Coordinator.DurationText);
        }

        [Fact]
        public async Task TheCatalogDurationIsNotReplacedByTheEnginesChangingLength()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            await rig.Coordinator.PlayTracksAsync([CoordinatorHarness.Row(1, duration: 200, status: TrackAudioStatus.Completed)], TestContext.Current.CancellationToken);

            rig.PlayBack.DurationSeconds = 201.2;
            rig.PlayBack.Advance(10);
            rig.PlayBack.DurationSeconds = 199.7;
            rig.PlayBack.Advance(11);

            Assert.Equal(200, rig.Coordinator.DurationSeconds);
            Assert.Equal("3:20", rig.Coordinator.DurationText);
        }

        [Fact]
        public async Task EngineErrorMessagesAreForwardedToTheShell()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);

            rig.PlayBack.ReportError("The decoder rejected the stream.");

            Assert.Equal(new[] { "The decoder rejected the stream." }, rig.Harness.ErrorMessages);
        }

        [Fact]
        public async Task StreamFailureReportsTheErrorAndNeverStartsAudio()
        {
            var server = new LibraryServer
            {
                Intercept = request => request.RequestUri!.AbsolutePath.EndsWith("/stream", StringComparison.Ordinal)
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : null,
            };

            await using var rig = CoordinatorRig.Create(
                signedIn: false,
                server: server,
                queueHandler: null,
                dispatcher: null);
            var track = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);

            await rig.Coordinator.PlayTrackAsync(track, TestContext.Current.CancellationToken);

            Assert.Empty(rig.PlayBack.PlayedUris);
            Assert.Single(rig.Harness.Errors);
            Assert.True(rig.Harness.ClearErrorCount >= 1);
            Assert.Same(track, rig.Coordinator.CurrentTrack);
        }

        [Fact]
        public async Task ResetPrivateStateClearsQueueFlagsAndCurrentTrack()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            await rig.Coordinator.PlayTracksAsync(
            [
                CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200),
                CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200)
            ], TestContext.Current.CancellationToken);
            await rig.Coordinator.ToggleShuffleAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.ToggleRepeatAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.ResetPrivateStateAsync(TestContext.Current.CancellationToken);

            Assert.Empty(rig.Coordinator.CurrentQueue);
            Assert.Empty(rig.Coordinator.Queue);
            Assert.Null(rig.Coordinator.CurrentTrack);
            Assert.False(rig.Coordinator.IsShuffle);
            Assert.False(rig.Coordinator.IsRepeat);
            Assert.True(rig.PlayBack.StopCalls > 0);
        }

        [Fact]
        public async Task AnonymousEndOfTrackStopsAndInterruptsWithoutAdvancing()
        {
            await using var rig = CoordinatorRig.Create(
                signedIn: false,
                queueHandler: null,
                dispatcher: null,
                server: null);
            await rig.Coordinator.PlayTrackAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200), TestContext.Current.CancellationToken);
            var stopsBefore = rig.PlayBack.StopCalls;

            rig.PlayBack.RaiseEnded();

            Assert.Equal(stopsBefore + 1, rig.PlayBack.StopCalls);
            Assert.Single(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task EndOfTrackAdvancesTheSignedInQueue()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var second = CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200);
            await rig.Coordinator.PlayTracksAsync([CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200), second], TestContext.Current.CancellationToken);

            rig.PlayBack.RaiseEnded();
            await rig.PlayBack.WaitForPlayCountAsync(2);

            Assert.Same(second, rig.Coordinator.CurrentTrack);
        }

        [Fact]
        public async Task EndOfTrackReplaysTheCurrentTrackWhenRepeatIsOn()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            var first = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            var second = CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200);
            await rig.Coordinator.PlayTracksAsync([first, second], TestContext.Current.CancellationToken);
            await rig.Coordinator.ToggleRepeatAsync(TestContext.Current.CancellationToken);

            rig.PlayBack.RaiseEnded();
            await rig.PlayBack.WaitForPlayCountAsync(2);

            Assert.Same(first, rig.Coordinator.CurrentTrack);
        }

        [Fact]
        public async Task StaleStreamResponseCannotReplaceANewerTrack()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var server = new LibraryServer();
            var first = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            var second = CoordinatorHarness.Row(2, status: TrackAudioStatus.Completed, duration: 200);
            server.StreamGates[first.Id] = gate.Task;
            await using var rig = CoordinatorRig.Create(
                signedIn: false,
                server: server,
                queueHandler: null,
                dispatcher: null);

            var slowStart = rig.Coordinator.PlayTrackAsync(first, TestContext.Current.CancellationToken);
            await rig.Coordinator.PlayTrackAsync(second, TestContext.Current.CancellationToken);
            gate.SetResult();
            await slowStart;

            var uri = Assert.Single(rig.PlayBack.PlayedUris);
            Assert.Contains("ticket-" + second.Id.ToString("N"), uri.AbsoluteUri, StringComparison.Ordinal);
            Assert.Same(second, rig.Coordinator.CurrentTrack);
            Assert.Empty(rig.Harness.Errors);
        }

        [Fact]
        public async Task IdentityChangeCancelsAPendingStream()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var server = new LibraryServer();
            var track = CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200);
            server.StreamGates[track.Id] = gate.Task;
            await using var rig = CoordinatorRig.Create(
                server: server,
                signedIn: true,
                queueHandler: null,
                dispatcher: null);

            var pending = rig.Coordinator.PlayTracksAsync([track], TestContext.Current.CancellationToken);
            rig.Coordinator.OnIdentityChanged();
            gate.SetResult();
            await pending;

            Assert.Empty(rig.PlayBack.PlayedUris);
            Assert.Empty(rig.Harness.Errors);
        }
    }
}
