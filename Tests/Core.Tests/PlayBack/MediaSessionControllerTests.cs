using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack.MediaSession;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class MediaSessionControllerTests
    {
        static readonly Guid _otherDevice = Guid.Parse("0d000000-0000-0000-0000-000000000001");

        [Fact]
        public async Task NothingIsShownBeforeAnyTrackIsLoaded()
        {
            await using var rig = CreateRig();
            using var controller = CreateController(rig, new RecordingMediaSessionPresenter());

            Assert.Empty(controller.Presenter.Shown);
        }

        [Fact]
        public async Task PlayingATrackShowsItsDetailsAndTheQueueLimits()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);

            await PlayAsync(rig, count: 2);

            var state = presenter.Shown[^1];
            Assert.Equal("Track 1", state.Title);
            Assert.True(state.IsPlaying);
            Assert.True(state.CanSeek);
            Assert.True(state.CanGoNext);
            Assert.True(state.CanGoPrevious);
            Assert.Equal(200, state.DurationSeconds);
        }

        [Fact]
        public async Task AnonymousPlayBackShowsItsControls()
        {
            await using var rig = CoordinatorRig.Create(
                signedIn: false,
                queueHandler: new RemoteQueueHandler(),
                dispatcher: null,
                server: null);
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);

            await PlayAsync(rig, count: 1);

            Assert.Equal("Track 1", presenter.Shown[^1].Title);
            Assert.True(presenter.Shown[^1].IsPlaying);
        }

        [Fact]
        public async Task PausingPublishesThePausedState()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 1);

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.False(presenter.Shown[^1].IsPlaying);
        }

        [Fact]
        public async Task PlayBackProgressDoesNotRepublishTheState()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 1);
            var published = presenter.Shown.Count;

            rig.PlayBack.Advance(1);
            rig.Time.Advance(TimeSpan.FromSeconds(1));
            rig.PlayBack.Advance(1);
            rig.Time.Advance(TimeSpan.FromSeconds(1));

            Assert.Equal(published, presenter.Shown.Count);
        }

        [Fact]
        public async Task ASeekJumpIsPublishedWithTheNewPosition()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 1);

            rig.PlayBack.Advance(60);

            Assert.Equal(60, presenter.Shown[^1].PositionSeconds);
        }

        [Fact]
        public async Task PlayAndPauseRequestsToggleThePlayerOnlyWhenTheStateDiffers()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 1);
            rig.PlayBack.Advance(10);

            presenter.RaisePlay();
            Assert.Equal(0, rig.PlayBack.PauseCalls);

            presenter.RaisePause();
            presenter.RaisePause();
            Assert.False(rig.NowPlaying.IsPlaying);
            Assert.Equal(1, rig.PlayBack.PauseCalls);
            Assert.Equal(0, rig.PlayBack.ResumeCalls);

            presenter.RaisePlay();
            Assert.True(rig.NowPlaying.IsPlaying);
            Assert.Equal(1, rig.PlayBack.ResumeCalls);
        }

        [Fact]
        public async Task NextAndPreviousRequestsMoveThroughTheQueue()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 2);

            presenter.RaiseNext();
            await rig.PlayBack.WaitForPlayCountAsync(2).WaitAsync(TestContext.Current.CancellationToken);

            Assert.Equal("Track 2", rig.NowPlaying.CurrentTrack?.Title);
        }

        [Fact]
        public async Task ASeekRequestSeeksTheEngine()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 1);

            presenter.RaiseSeek(75);

            Assert.Equal([75d], rig.PlayBack.Seeks);
        }

        [Fact]
        public async Task CommandsAreIgnoredWhenNothingIsLoaded()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);

            presenter.RaisePlay();
            presenter.RaiseNext();
            presenter.RaiseSeek(10);
            await PlayAsync(rig, count: 1);

            Assert.Single(rig.PlayBack.PlayedUris);
            Assert.Empty(rig.PlayBack.Seeks);
            Assert.Equal(0, rig.PlayBack.ResumeCalls);
        }

        [Fact]
        public async Task ASharedQueueOwnedByAnotherDeviceShowsNothingAndNeverPlaysHere()
        {
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(
                    RemoteQueueSnapshots.Respond(
                        Create(3, [1, 2], 2, _otherDevice, isPlaying: true, positionSeconds: 42,
                            positionRevision: 1, shuffle: false, repeat: PlayBackRepeatMode.Off))),
            };
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);
            presenter.RaisePlay();
            presenter.RaiseNext();
            presenter.RaiseSeek(10);
            await rig.RemotePlayBack.ToggleRepeatAsync(TestContext.Current.CancellationToken);

            Assert.Empty(presenter.Shown);
            Assert.Empty(rig.PlayBack.PlayedUris);
            Assert.Empty(rig.PlayBack.Seeks);
        }

        [Fact]
        public async Task TheControlsAreHiddenWhenPlayBackMovesToAnotherDevice()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 1);
            var published = presenter.Shown.Count;

            ((InMemoryRemoteQueue)rig.Remote).MoveToDevice(_otherDevice);

            Assert.Equal(1, presenter.HideCount);
            Assert.Equal(published, presenter.Shown.Count);
        }

        [Fact]
        public async Task RequestsAreIgnoredWhilePlayBackIsOnAnotherDevice()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 2);
            var remote = (InMemoryRemoteQueue)rig.Remote;
            remote.MoveToDevice(_otherDevice);
            var untouched = remote.Snapshot;

            presenter.RaisePause();
            presenter.RaisePlay();
            presenter.RaiseNext();
            presenter.RaisePrevious();
            presenter.RaiseSeek(75);

            Assert.Same(untouched, remote.Snapshot);
        }

        [Fact]
        public async Task ClosingTheControllerHidesTheControls()
        {
            await using var rig = CreateRig();
            var presenter = new RecordingMediaSessionPresenter();
            using var controller = CreateController(rig, presenter);
            await PlayAsync(rig, count: 1);

            controller.Dispose();

            Assert.Equal(1, presenter.HideCount);
        }

        static CoordinatorRig CreateRig() =>
            CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);

        static async Task PlayAsync(CoordinatorRig rig, int count)
        {
            var tracks = Enumerable.Range(1, count)
                .Select(number => CoordinatorHarness.Row(number, status: TrackAudioStatus.Completed, duration: 200))
                .ToArray();

            await rig.PlayAsync(tracks);
        }

        static ControllerHandle CreateController(CoordinatorRig rig, RecordingMediaSessionPresenter presenter) =>
            new ControllerHandle(
                presenter,
                new MediaSessionController(
                    rig.Coordinator,
                    rig.NowPlaying,
                    rig.Queue,
                    presenter,
                    new ImmediateUiDispatcher(),
                    rig.Harness.Background,
                    rig.Time));

        sealed class ControllerHandle(RecordingMediaSessionPresenter presenter, MediaSessionController controller)
            : IDisposable
        {
            public RecordingMediaSessionPresenter Presenter { get; } = presenter;

            public void Dispose() => controller.Dispose();
        }
    }
}
