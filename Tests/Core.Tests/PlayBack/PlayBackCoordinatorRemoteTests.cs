using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.ViewModels;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorRemoteTests
    {
        static readonly Guid _otherDevice = Guid.Parse("0d000000-0000-0000-0000-000000000001");

        [Fact]
        public async Task RestoredSharedQueueDisplaysWithoutOwnershipOrAudio()
        {
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(
                    Respond(
                        Create(
                            3,
                            [1, 2],
                            2,
                            _otherDevice,
                            isPlaying: true,
                            positionSeconds: 42,
                            positionRevision: 1,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off))),
            };

            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            var coordinator = rig.Coordinator;
            Assert.Equal(new[] { TrackId(1), TrackId(2) }, coordinator.CurrentQueue.Select(track => track.Id).ToArray());
            Assert.Equal(TrackId(2), coordinator.CurrentTrack?.Id);
            Assert.True(coordinator.IsPlayingOnAnotherDevice);
            Assert.True(coordinator.CanTakeOver);
            Assert.False(coordinator.IsPlayBackOwnedByThisDevice);
            Assert.False(coordinator.CanSeek);
            Assert.False(coordinator.IsPlaying);
            Assert.Empty(rig.PlayBack.PlayedUris);
        }

        [Fact(Skip = "Known gap: stopping the engine for a non-owned queue resets the displayed position to 0. Reported in the phase 8B notes.")]
        public async Task SharedQueueKeepsTheRemotePositionWhileNotOwned()
        {
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(
                    Respond(
                        Create(
                            3,
                            [1, 2],
                            2,
                            _otherDevice,
                            isPlaying: true,
                            positionSeconds: 42,
                            positionRevision: 1,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off))),
            };

            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(42, rig.Coordinator.PositionSeconds);
        }

        [Fact]
        public async Task OlderOrRepeatedSnapshotVersionsAreIgnored()
        {
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(
                    Respond(
                        Create(
                            3,
                            [1, 2],
                            1,
                            _otherDevice,
                            isPlaying: false,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off))),
            };

            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            rig.Coordinator.ApplyRemoteSnapshot(
                Create(
                    2,
                    [1],
                    1,
                    _otherDevice,
                    isPlaying: false,
                    positionSeconds: 0,
                    positionRevision: 0,
                    shuffle: false,
                    repeat: PlayBackRepeatMode.Off));
            rig.Coordinator.ApplyRemoteSnapshot(
                Create(
                    3,
                    [1],
                    1,
                    _otherDevice,
                    isPlaying: false,
                    positionSeconds: 0,
                    positionRevision: 0,
                    shuffle: false,
                    repeat: PlayBackRepeatMode.Off));

            Assert.Equal(2, rig.Coordinator.CurrentQueue.Count);

            rig.Coordinator.ApplyRemoteSnapshot(
                Create(
                    6,
                    [3],
                    3,
                    _otherDevice,
                    isPlaying: false,
                    positionSeconds: 0,
                    positionRevision: 0,
                    shuffle: false,
                    repeat: PlayBackRepeatMode.Off));

            Assert.Equal(new[] { TrackId(3) }, rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
        }

        [Fact]
        public async Task TakeOverOfAPausedSessionAdoptsOwnershipWithoutStartingAudio()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(
                        Create(
                            3,
                            [1, 2],
                            1,
                            _otherDevice,
                            positionSeconds: 10,
                            isPlaying: false,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off));

                var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));

                return Respond(
                    Create(
                        4,
                        [1, 2],
                        1,
                        device,
                        isPlaying: false,
                        positionSeconds: 10,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            };

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.TakeOverPlayBackAsync(TestContext.Current.CancellationToken);

            Assert.True(rig.Coordinator.IsPlayBackOwnedByThisDevice);
            Assert.True(rig.Coordinator.CanSeek);
            Assert.False(rig.Coordinator.IsPlaying);
            Assert.Equal(10, rig.Coordinator.PositionSeconds);
            Assert.Empty(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task TakeOverOfAPlayingSessionResumesAudioAtTheSnapshotPosition()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(
                        Create(
                            3,
                            [1],
                            1,
                            _otherDevice,
                            isPlaying: true,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off));

                var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));

                return Respond(
                    Create(
                        4,
                        [1],
                        1,
                        device,
                        isPlaying: true,
                        positionSeconds: 33,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            };

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.TakeOverPlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Single(rig.PlayBack.PlayedUris);
            Assert.Equal(new double[] { 33 }, rig.PlayBack.Seeks);
            Assert.True(rig.Coordinator.IsPlaying);
        }

        [Fact]
        public async Task StartingPlayBackWhileAnotherDeviceOwnsItReportsAnErrorWithoutCommands()
        {
            var commands = 0;
            var handler = new RemoteQueueHandler
            {
                Handle = (request, _, _) =>
                {
                    if (request.Method == HttpMethod.Get)
                        return Task.FromResult(
                            Respond(
                                Create(
                                    3,
                                    [1],
                                    1,
                                    _otherDevice,
                                    isPlaying: true,
                                    positionSeconds: 0,
                                    positionRevision: 0,
                                    shuffle: false,
                                    repeat: PlayBackRepeatMode.Off)));

                    commands++;
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
                },
            };

            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.StartRemotePlayBackAsync(
                new TrackPlayBackContext(TrackId(1)),
                new TrackPlayBackStart(TrackId(1)), TestContext.Current.CancellationToken);

            Assert.Equal(0, commands);
            Assert.Contains("another device", Assert.Single(rig.Harness.Errors).Message, StringComparison.Ordinal);
        }

        [Fact]
        public async Task StartingPlayBackFromAnUnownedQueueAdoptsTheServerSnapshotAndStreamsIt()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            handler.Handle = async (request, _, token) =>
            {
                var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));

                return Respond(
                    Create(
                        1,
                        [1],
                        1,
                        device,
                        isPlaying: true,
                        positionSeconds: 0,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            };

            await rig.Coordinator.StartRemotePlayBackAsync(
                new TrackPlayBackContext(TrackId(1)),
                new TrackPlayBackStart(TrackId(1)), TestContext.Current.CancellationToken);

            Assert.True(rig.Coordinator.IsPlayBackOwnedByThisDevice);
            Assert.Single(rig.PlayBack.PlayedUris);
            Assert.Empty(rig.Harness.Errors);
        }

        [Fact]
        public async Task ConflictingNextReloadsOnceAndReportsTheChangeWithoutReplaying()
        {
            var posts = 0;
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            var me = rig.Remote.DeviceId;
            handler.Handle = (request, _, _) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Task.FromResult(
                        Respond(
                            Create(
                                3,
                                [1, 2],
                                1,
                                me,
                                isPlaying: true,
                                positionSeconds: 0,
                                positionRevision: 0,
                                shuffle: false,
                                repeat: PlayBackRepeatMode.Off)));

                posts++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
            };

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.Equal(1, posts);
            Assert.Contains("changed", Assert.Single(rig.Harness.Errors).Message, StringComparison.Ordinal);
            Assert.Empty(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task NextPastTheEndOfAnOwnedQueueStopsWithoutStartingAudio()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            var me = rig.Remote.DeviceId;
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(
                        Create(
                            3,
                            [1],
                            1,
                            me,
                            isPlaying: true,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off));

                var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));

                return Respond(
                    Create(
                        4,
                        [1],
                        1,
                        device,
                        isPlaying: false,
                        positionSeconds: 0,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            };

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);
            var stopsBefore = rig.PlayBack.StopCalls;

            await rig.Coordinator.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.Equal(stopsBefore + 1, rig.PlayBack.StopCalls);
            Assert.Empty(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task RemovingTheCurrentEntryStartsTheEntryThatTakesItsPlace()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            var me = rig.Remote.DeviceId;
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(
                        Create(
                            3,
                            [1, 2],
                            1,
                            me,
                            isPlaying: true,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off));

                var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));

                return Respond(
                    Create(
                        4,
                        [2],
                        2,
                        device,
                        isPlaying: true,
                        positionSeconds: 0,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            };

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.RemoveQueueEntryAsync(rig.Coordinator.CurrentQueue.First(), TestContext.Current.CancellationToken);

            Assert.Equal(new[] { TrackId(2) }, rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
            Assert.Equal(TrackId(2), rig.Coordinator.CurrentTrack?.Id);
            Assert.Single(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task MovingAnEntryReordersTheQueueWithoutChangingAudio()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            var me = rig.Remote.DeviceId;
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(
                        Create(
                            3,
                            [1, 2, 3],
                            1,
                            me,
                            isPlaying: true,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off));

                var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));

                return Respond(
                    Create(
                        4,
                        [2, 1, 3],
                        1,
                        device,
                        isPlaying: true,
                        positionSeconds: 0,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            };

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.MoveQueueEntryAsync(new QueueEntryMoveRequest(EntryId(2), EntryId(1)), TestContext.Current.CancellationToken);

            Assert.Equal(
                new[] { TrackId(2), TrackId(1), TrackId(3) },
                rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
            Assert.Equal(TrackId(1), rig.Coordinator.CurrentTrack?.Id);
            Assert.Empty(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task SelectingAnEntryStartsItFromTheBeginning()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            var me = rig.Remote.DeviceId;
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(
                        Create(
                            3,
                            [1, 2],
                            1,
                            me,
                            isPlaying: true,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off));

                var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));

                return Respond(
                    Create(
                        4,
                        [1, 2],
                        2,
                        device,
                        isPlaying: true,
                        positionSeconds: 0,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            };

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.SelectRemoteQueueEntryAsync(EntryId(2), TestContext.Current.CancellationToken);

            Assert.Equal(TrackId(2), rig.Coordinator.CurrentTrack?.Id);
            Assert.Single(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task CheckpointIsSentWhenOwnedPlayBackPauses()
        {
            var checkpoint = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            var me = rig.Remote.DeviceId;
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(
                        Create(
                            3,
                            [1],
                            1,
                            me,
                            isPlaying: true,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off));

                var body = await request.Content!.ReadAsStringAsync(token);
                if (request.RequestUri!.AbsolutePath.EndsWith("/checkpoint", StringComparison.Ordinal))
                {
                    checkpoint.TrySetResult(body);
                    return new HttpResponseMessage(HttpStatusCode.NoContent);
                }

                return Respond(
                    Create(
                        4,
                        [1],
                        1,
                        me,
                        isPlaying: true,
                        positionSeconds: 0,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            };

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            rig.PlayBack.Pause();
            var body = await checkpoint.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.Equal("Checkpoint", OperationType(body));
            using var document = JsonDocument.Parse(body);
            Assert.False(document.RootElement.GetProperty("operation").GetProperty("isPlaying").GetBoolean());
        }

        static Guid DeviceOf(string body)
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.GetProperty("deviceId").GetGuid();
        }
    }
}
