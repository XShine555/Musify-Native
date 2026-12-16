using System.Net;
using Musify.Native.Core.Models.Playback;
using static Musify.Native.Core.Tests.Playback.PlaybackSnapshotFactory;

namespace Musify.Native.Core.Tests.Playback
{
    // Controls on the device that plays the audio must answer from the engine, and must never be pulled back by the
    // server's older copy of the position.
    public sealed class PlaybackCoordinatorOwnedControlTests
    {
        const double StaleCheckpointSeconds = 5;

        const double PlayedSeconds = 60;

        [Fact]
        public async Task PausingAnswersFromTheEngineBeforeTheServerReplies()
        {
            await using var session = await OwnedSession.StartAsync(
                holdReplies: true,
                new ControlReply(IsPlaying: false, StaleCheckpointSeconds, PositionRevision: 1));

            await session.Rig.Coordinator.TogglePlaybackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(1, session.Rig.Playback.PauseCalls);
            Assert.Equal(0, session.AppliedCommandCount);
            await session.ReleaseRepliesAndWaitForCommandsAsync(1);
        }

        [Fact]
        public async Task PausingDoesNotRewindToTheServersOlderCheckpoint()
        {
            await using var session = await OwnedSession.StartAsync(
                holdReplies: false,
                new ControlReply(IsPlaying: false, StaleCheckpointSeconds, PositionRevision: 1));
            session.Rig.Playback.Advance(PlayedSeconds);

            await session.Rig.Coordinator.TogglePlaybackAsync(TestContext.Current.CancellationToken);
            await session.WaitForCommandsAsync(1);

            Assert.Empty(session.Rig.Playback.Seeks);
            Assert.Equal(PlayedSeconds, session.Rig.Coordinator.PositionSeconds);
        }

        [Fact]
        public async Task ResumingDoesNotRewindToTheServersOlderCheckpoint()
        {
            await using var session = await OwnedSession.StartAsync(
                holdReplies: false,
                new ControlReply(IsPlaying: false, StaleCheckpointSeconds, PositionRevision: 1),
                new ControlReply(IsPlaying: true, StaleCheckpointSeconds, PositionRevision: 2));
            session.Rig.Playback.Advance(PlayedSeconds);
            await session.Rig.Coordinator.TogglePlaybackAsync(TestContext.Current.CancellationToken);
            await session.WaitForCommandsAsync(1);

            await session.Rig.Coordinator.TogglePlaybackAsync(TestContext.Current.CancellationToken);
            await session.WaitForCommandsAsync(2);

            Assert.Equal(1, session.Rig.Playback.ResumeCalls);
            Assert.Empty(session.Rig.Playback.Seeks);
            Assert.Equal(PlayedSeconds, session.Rig.Coordinator.PositionSeconds);
        }

        [Fact]
        public async Task SeekingMovesTheEngineBeforeTheServerReplies()
        {
            await using var session = await OwnedSession.StartAsync(
                holdReplies: true,
                new ControlReply(IsPlaying: true, PositionSeconds: 30, PositionRevision: 1));

            await session.Rig.Coordinator.SeekAsync(30, TestContext.Current.CancellationToken);

            Assert.Equal(new double[] { 30 }, session.Rig.Playback.Seeks);
            Assert.Equal(30, session.Rig.Coordinator.PositionSeconds);
            Assert.Equal(0, session.AppliedCommandCount);
            await session.ReleaseRepliesAndWaitForCommandsAsync(1);
        }

        [Fact]
        public async Task TheServerEchoOfOwnSeekDoesNotSeekTheEngineAgain()
        {
            await using var session = await OwnedSession.StartAsync(
                holdReplies: false,
                new ControlReply(IsPlaying: true, PositionSeconds: 30, PositionRevision: 1));

            await session.Rig.Coordinator.SeekAsync(30, TestContext.Current.CancellationToken);
            await session.WaitForCommandsAsync(1);

            Assert.Equal(new double[] { 30 }, session.Rig.Playback.Seeks);
        }

        sealed record ControlReply(bool IsPlaying, double PositionSeconds, long PositionRevision);

        // A fake server for a device that owns the queue and has an entry playing. Every request gets a new version, as
        // a real server does, and the replies to playback commands come from the list the test gives.
        sealed class OwnedSession : IAsyncDisposable
        {
            readonly Lock _gate = new();

            readonly Queue<ControlReply> _replies;

            readonly List<long> _commandVersions = [];

            readonly List<long> _appliedVersions = [];

            readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

            readonly bool _holdReplies;

            readonly Guid _device;

            long _serverVersion = 3;

            TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

            OwnedSession(CoordinatorRig rig, bool holdReplies, IEnumerable<ControlReply> replies)
            {
                Rig = rig;
                _holdReplies = holdReplies;
                _replies = new Queue<ControlReply>(replies);
                _device = rig.Remote.DeviceId;
            }

            public CoordinatorRig Rig { get; }

            // The first command is the select that started the audio, which the tests do not count.
            public int AppliedCommandCount
            {
                get
                {
                    lock (_gate)
                        return _commandVersions.Skip(1).Count(_appliedVersions.Contains);
                }
            }

            public static async Task<OwnedSession> StartAsync(bool holdReplies, params ControlReply[] replies)
            {
                var handler = new RemoteQueueHandler();
                var rig = CoordinatorRig.Create(queueHandler: handler, signedIn: true, dispatcher: null, server: null);
                var session = new OwnedSession(rig, holdReplies, replies);
                rig.Remote.SnapshotChanged += session.OnSnapshotChanged;
                handler.Handle = session.HandleAsync;

                await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);
                await rig.Coordinator.SelectRemoteQueueEntryAsync(EntryId(2), TestContext.Current.CancellationToken);

                return session;
            }

            public async Task ReleaseRepliesAndWaitForCommandsAsync(int count)
            {
                _release.TrySetResult();
                await WaitForCommandsAsync(count);
            }

            public async Task WaitForCommandsAsync(int count)
            {
                while (true)
                {
                    Task changed;
                    lock (_gate)
                    {
                        if (_commandVersions.Skip(1).Count(_appliedVersions.Contains) >= count)
                            return;

                        changed = _changed.Task;
                    }

                    await changed.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                }
            }

            public ValueTask DisposeAsync()
            {
                _release.TrySetResult();

                return Rig.DisposeAsync();
            }

            void OnSnapshotChanged(PlaybackSnapshot snapshot)
            {
                TaskCompletionSource previous;
                lock (_gate)
                {
                    _appliedVersions.Add(snapshot.Version);
                    previous = _changed;
                    _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                previous.TrySetResult();
            }

            async Task<HttpResponseMessage> HandleAsync(HttpRequestMessage request, int requestNumber, CancellationToken token)
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(Build(_serverVersion, 1, isPlaying: true, 0, 0));

                await request.Content!.ReadAsStringAsync(token);
                var version = Interlocked.Increment(ref _serverVersion);
                if (request.RequestUri!.AbsolutePath.EndsWith("/checkpoint", StringComparison.Ordinal))
                    return new HttpResponseMessage(HttpStatusCode.NoContent);

                ControlReply? reply = null;
                lock (_gate)
                {
                    var isSelect = _commandVersions.Count == 0;
                    _commandVersions.Add(version);
                    if (!isSelect)
                        reply = _replies.Dequeue();
                }

                if (reply == null)
                    return Respond(Build(version, 2, isPlaying: true, 0, 0));

                if (_holdReplies)
                    await _release.Task.WaitAsync(token);

                return Respond(Build(version, 2, reply.IsPlaying, reply.PositionSeconds, reply.PositionRevision));
            }

            PlaybackSnapshot Build(long version, int currentTrack, bool isPlaying, double positionSeconds, long positionRevision) =>
                Create(
                    version,
                    [1, 2],
                    currentTrack,
                    _device,
                    isPlaying,
                    positionSeconds,
                    positionRevision,
                    shuffle: false,
                    repeat: PlaybackRepeatMode.Off);
        }
    }
}
