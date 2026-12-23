using System.Net;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorDispatchTests
    {
        [Fact]
        public async Task SnapshotWithAnUnknownRepeatModeIsRejectedInsteadOfCountingAsRepeat()
        {
            var dispatcher = new QueuedDispatcher();
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(
                    Respond(
                        Create(
                            3,
                            [1, 2],
                            1,
                            Guid.NewGuid(),
                            isPlaying: false,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Unknown))),
            };
            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                dispatcher: dispatcher,
                signedIn: true,
                server: null);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Throws<InvalidDataException>(dispatcher.RunPending);

            Assert.False(rig.Coordinator.IsRepeat);
        }

        [Fact]
        public async Task ExternalSnapshotsAreAppliedOnlyWhenTheDispatcherRuns()
        {
            var dispatcher = new QueuedDispatcher();
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(
                    Respond(
                        Create(
                            3,
                            [1, 2],
                            1,
                            Guid.NewGuid(),
                            isPlaying: false,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off))),
            };

            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                dispatcher: dispatcher,
                signedIn: true,
                server: null);

            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1, dispatcher.PendingCount);
            Assert.Empty(rig.Coordinator.Queue);

            dispatcher.RunPending();

            Assert.Equal(2, rig.Coordinator.Queue.Count);
        }

        [Fact]
        public async Task AccountChangeResetsTheRemoteQueueOnTheDispatcher()
        {
            var dispatcher = new QueuedDispatcher();
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(
                    Respond(
                        Create(
                            3,
                            [1, 2],
                            1,
                            Guid.NewGuid(),
                            isPlaying: true,
                            positionSeconds: 0,
                            positionRevision: 0,
                            shuffle: false,
                            repeat: PlayBackRepeatMode.Off))),
            };

            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                dispatcher: dispatcher,
                signedIn: true,
                server: null);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);
            dispatcher.RunPending();

            rig.Authentication.SetUser(new AuthenticatedUser("second-owner", "Second"));

            Assert.Equal(1, rig.Harness.RemoteSessionResets);
            Assert.Equal(1, dispatcher.PendingCount);

            dispatcher.RunPending();

            Assert.Empty(rig.Coordinator.Queue);
            Assert.Null(rig.Coordinator.CurrentTrack);
            Assert.False(rig.Coordinator.IsPlaying);
        }

        [Fact]
        public async Task RemoteRestoreFailureIsReportedThroughTheDispatcher()
        {
            var dispatcher = new QueuedDispatcher();
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)),
            };

            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                dispatcher: dispatcher,
                signedIn: true,
                server: null);

            var error = await Assert.ThrowsAsync<MusifyApiException>(
                () => rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken));

            Assert.Empty(rig.Harness.Errors);

            dispatcher.RunPending();

            Assert.Same(error, Assert.Single(rig.Harness.Errors));
        }

        [Fact]
        public async Task PollingWaitsForItsIntervalAndStopsWhenCancelled()
        {
            var requests = 0;
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) =>
                {
                    requests++;
                    return Task.FromResult(
                        Respond(
                            Create(
                                1,
                                [1],
                                1,
                                Guid.NewGuid(),
                                isPlaying: false,
                                positionSeconds: 0,
                                positionRevision: 0,
                                shuffle: false,
                                repeat: PlayBackRepeatMode.Off)));
                },
            };

            await using var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            using var cancellation = new CancellationTokenSource();

            rig.Coordinator.StartRemotePolling(cancellation.Token);
            await cancellation.CancelAsync();

            Assert.Equal(0, requests);
        }

        [Fact]
        public async Task PollingWithoutARemoteQueueIsANoOp()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);

            rig.Coordinator.StartRemotePolling(TestContext.Current.CancellationToken);

            Assert.False(rig.Coordinator.HasRemoteQueue);
            Assert.Empty(rig.Harness.Errors);
        }

        [Fact]
        public async Task OwnershipPropertiesReflectTheRemoteQueueWithoutAQueue()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);

            Assert.True(rig.Coordinator.IsPlayBackOwnedByThisDevice);
            Assert.False(rig.Coordinator.IsPlayingOnAnotherDevice);
            Assert.False(rig.Coordinator.CanTakeOver);
            Assert.False(rig.Coordinator.CanSeek);
        }
    }
}
