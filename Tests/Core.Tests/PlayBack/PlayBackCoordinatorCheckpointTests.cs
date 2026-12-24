using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.PlayBack;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorCheckpointTests
    {
        const double PlayedSeconds = 60;

        static readonly TimeSpan _checkpointInterval = TimeSpan.FromSeconds(15);

        [Fact]
        public async Task StartingATrackDoesNotReportItAsPausedAtTheBeginning()
        {
            await using var session = await CheckpointSession.StartAsync();

            await session.Rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            await session.WaitForQueuedCommandsAsync();
            Assert.Equal(2, session.Rig.PlayBack.PlayedUris.Count);
            Assert.Empty(session.Checkpoints);
        }

        [Fact]
        public async Task PlayingReportsTheRealPosition()
        {
            await using var session = await CheckpointSession.StartAsync();
            session.Rig.Time.Advance(_checkpointInterval);

            session.Rig.PlayBack.Advance(PlayedSeconds);

            var checkpoint = await session.WaitForCheckpointAsync();
            Assert.True(checkpoint.IsPlaying);
            Assert.Equal(PlayedSeconds, checkpoint.PositionSeconds);
        }

        [Fact]
        public async Task ARepeatedPausedStateIsReportedOnce()
        {
            await using var session = await CheckpointSession.StartAsync();

            session.Rig.PlayBack.Pause();
            session.Rig.PlayBack.Pause();

            Assert.False((await session.WaitForCheckpointAsync()).IsPlaying);
            await session.WaitForQueuedCommandsAsync();
            Assert.Single(session.Checkpoints);
        }

        [Fact]
        public async Task AnEndThatArrivesWhileTheNextTrackLoadsDoesNotSkipIt()
        {
            await using var session = await CheckpointSession.StartAsync();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            session.Rig.PlayBack.PlayGate = gate.Task;

            var next = session.Rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);
            await session.Rig.PlayBack.WaitForPlayCountAsync(2);
            session.Rig.PlayBack.RaiseEnded();
            gate.SetResult();
            await next;

            await session.WaitForQueuedCommandsAsync();
            Assert.DoesNotContain("Ended", session.Operations);
            Assert.Equal(TrackId(2), session.Rig.NowPlaying.CurrentTrack?.Id);
        }

        sealed record Checkpoint(double PositionSeconds, bool IsPlaying);

        sealed class CheckpointSession : IAsyncDisposable
        {
            readonly Lock _gate = new Lock();

            readonly List<Checkpoint> _checkpoints = [];

            readonly List<string> _operations = [];

            readonly TaskCompletionSource<Checkpoint> _firstCheckpoint =
                new TaskCompletionSource<Checkpoint>(TaskCreationOptions.RunContinuationsAsynchronously);

            long _version = 1;

            int _current = 1;

            CheckpointSession(CoordinatorRig rig)
            {
                Rig = rig;
            }

            public CoordinatorRig Rig { get; }

            public IReadOnlyList<Checkpoint> Checkpoints
            {
                get
                {
                    lock (_gate)
                        return _checkpoints.ToArray();
                }
            }

            public IReadOnlyList<string> Operations
            {
                get
                {
                    lock (_gate)
                        return _operations.ToArray();
                }
            }

            public static async Task<CheckpointSession> StartAsync()
            {
                var handler = new RemoteQueueHandler();
                var rig = CoordinatorRig.Create(queueHandler: handler, signedIn: true, dispatcher: null, server: null);
                var session = new CheckpointSession(rig);
                handler.Handle = session.HandleAsync;
                await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);
                await rig.Coordinator.SelectRemoteQueueEntryAsync(EntryId(1), TestContext.Current.CancellationToken);

                return session;
            }

            public Task<Checkpoint> WaitForCheckpointAsync() =>
                _firstCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            public Task WaitForQueuedCommandsAsync() =>
                Rig.RemotePlayBack.ToggleRepeatAsync(TestContext.Current.CancellationToken);

            public ValueTask DisposeAsync() => Rig.DisposeAsync();

            async Task<HttpResponseMessage> HandleAsync(HttpRequestMessage request, int requestNumber, CancellationToken token)
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(Build());

                using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
                var operation = document.RootElement.GetProperty("operation");
                var type = operation.GetProperty("type").GetString()!;
                Interlocked.Increment(ref _version);
                lock (_gate)
                    _operations.Add(type);

                if (type == "Checkpoint")
                {
                    Record(new Checkpoint(
                        operation.GetProperty("positionSeconds").GetDouble(),
                        operation.GetProperty("isPlaying").GetBoolean()));

                    return new HttpResponseMessage(HttpStatusCode.NoContent);
                }

                if (type == "Next" || type == "Ended")
                    _current++;

                return Respond(Build());
            }

            void Record(Checkpoint checkpoint)
            {
                lock (_gate)
                    _checkpoints.Add(checkpoint);

                _firstCheckpoint.TrySetResult(checkpoint);
            }

            PlayBackSnapshot Build() => Create(
                Interlocked.Read(ref _version),
                [1, 2, 3],
                _current,
                Rig.Remote.DeviceId,
                isPlaying: true,
                positionSeconds: 0,
                positionRevision: _current,
                shuffle: false,
                repeat: PlayBackRepeatMode.Off);
        }
    }
}
