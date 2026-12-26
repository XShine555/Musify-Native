using System.Net;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorAudioErrorTests
    {
        const double LastPositionSeconds = 65;

        const string AudioError = "The stream ticket expired.";

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task PlayingAgainRequestsANewStreamAndContinuesFromTheLastPosition(bool signedIn)
        {
            await using var rig = await PlayAsync(signedIn, new LibraryServer { AnonymousFragmentSeconds = 0 });
            rig.PlayBack.Advance(LastPositionSeconds);
            rig.PlayBack.ReportError(AudioError);

            Assert.False(rig.NowPlaying.IsPlaying);
            Assert.Equal(LastPositionSeconds, rig.NowPlaying.PositionSeconds);
            Assert.Equal([AudioError], rig.Harness.ErrorMessages);

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(2, rig.PlayBack.PlayedUris.Count);
            Assert.Equal(0, rig.PlayBack.ResumeCalls);
            Assert.Equal([LastPositionSeconds], rig.PlayBack.Seeks);
            Assert.Equal(LastPositionSeconds, rig.NowPlaying.PositionSeconds);
            Assert.True(rig.NowPlaying.IsPlaying);
        }

        [Fact]
        public async Task TheServerKeepsTheLastPositionAsPaused()
        {
            await using var rig = await PlayAsync(signedIn: true, new LibraryServer());
            rig.PlayBack.Advance(LastPositionSeconds);

            rig.PlayBack.ReportError(AudioError);

            Assert.Equal(LastPositionSeconds, rig.Remote.Snapshot?.State.PositionSeconds);
            Assert.False(rig.Remote.Snapshot?.State.IsPlaying);
        }

        [Fact]
        public async Task TheLastPositionDoesNotDependOnTheServerSavingIt()
        {
            await using var rig = await PlayAsync(signedIn: true, new LibraryServer());
            ((InMemoryRemoteQueue)rig.Remote).RejectsCheckpoints = true;
            rig.PlayBack.Advance(LastPositionSeconds);
            rig.PlayBack.ReportError(AudioError);

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal([LastPositionSeconds], rig.PlayBack.Seeks);
        }

        [Fact]
        public async Task AFailedRetryKeepsTheLastPosition()
        {
            var isStreamAvailable = true;
            var server = new LibraryServer
            {
                Intercept = request => !isStreamAvailable
                    && request.RequestUri!.AbsolutePath.EndsWith("/stream", StringComparison.Ordinal)
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    : null
            };
            await using var rig = await PlayAsync(signedIn: true, server);
            rig.PlayBack.Advance(LastPositionSeconds);
            rig.PlayBack.ReportError(AudioError);
            isStreamAvailable = false;
            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(LastPositionSeconds, rig.NowPlaying.PositionSeconds);

            isStreamAvailable = true;
            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal([LastPositionSeconds], rig.PlayBack.Seeks);
            Assert.True(rig.NowPlaying.IsPlaying);
        }

        [Fact]
        public async Task AnErrorWhileTheStreamOpensDoesNotLeaveTheTrackPrepared()
        {
            await using var rig = await PlayAsync(signedIn: true, new LibraryServer());
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            rig.PlayBack.PlayGate = gate.Task;
            var restart = rig.Coordinator.SelectRemoteQueueEntryAsync(
                rig.Remote.Snapshot!.State.CurrentEntryId!.Value,
                TestContext.Current.CancellationToken);
            await rig.PlayBack.WaitForPlayCountAsync(2);

            rig.PlayBack.ReportError(AudioError);
            gate.SetResult();
            await restart;
            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(3, rig.PlayBack.PlayedUris.Count);
            Assert.Equal(0, rig.PlayBack.ResumeCalls);
        }

        [Fact]
        public async Task ASeekAfterTheErrorMovesTheNextStart()
        {
            await using var rig = await PlayAsync(signedIn: true, new LibraryServer());
            rig.PlayBack.Advance(LastPositionSeconds);
            rig.PlayBack.ReportError(AudioError);

            await rig.Coordinator.SeekAsync(120, TestContext.Current.CancellationToken);
            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(2, rig.PlayBack.PlayedUris.Count);
            Assert.Equal(120, rig.PlayBack.Seeks[^1]);
        }

        static async Task<CoordinatorRig> PlayAsync(bool signedIn, LibraryServer server)
        {
            var rig = CoordinatorRig.Create(signedIn, queueHandler: null, dispatcher: null, server);
            await rig.PlayAsync(CoordinatorHarness.Row(1, status: TrackAudioStatus.Completed, duration: 200));

            return rig;
        }
    }
}
