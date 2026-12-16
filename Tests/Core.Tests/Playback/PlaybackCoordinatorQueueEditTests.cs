using System.Text.Json;
using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;
using static Musify.Native.Core.Tests.Playback.PlaybackSnapshotFactory;

namespace Musify.Native.Core.Tests.Playback
{
    public sealed class PlaybackCoordinatorQueueEditTests
    {
        [Fact]
        public async Task PlayingATrackNextInsertsItBehindTheCurrentEntry()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var bodies = Answer(handler, rig.Remote.DeviceId, [1, 2], [1, 3, 2]);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            var row = CreateRow(3);

            await rig.Coordinator.InsertTracksAsync([row], PlaybackQueuePlacement.Next, TestContext.Current.CancellationToken);

            using var operation = Operation(bodies.Single());
            Assert.Equal("Insert", operation.RootElement.GetProperty("type").GetString());
            Assert.Equal("Next", operation.RootElement.GetProperty("placement").GetString());
            var context = operation.RootElement.GetProperty("context");
            Assert.Equal("Track", context.GetProperty("type").GetString());
            Assert.Equal(row.Id, context.GetProperty("id").GetGuid());
            Assert.Equal(
                new[] { TrackId(1), TrackId(3), TrackId(2) },
                rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
            Assert.Empty(rig.Playback.PlayedUris);
        }

        [Fact]
        public async Task AddingSeveralTracksToTheQueueSendsASelectionAtTheEnd()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var bodies = Answer(handler, rig.Remote.DeviceId, [1], [1, 2, 3]);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            var rows = new[] { CreateRow(2), CreateRow(3) };

            await rig.Coordinator.InsertTracksAsync(rows, PlaybackQueuePlacement.End, TestContext.Current.CancellationToken);

            using var operation = Operation(bodies.Single());
            Assert.Equal("End", operation.RootElement.GetProperty("placement").GetString());
            var context = operation.RootElement.GetProperty("context");
            Assert.Equal("Selection", context.GetProperty("type").GetString());
            Assert.Equal(
                rows.Select(row => row.Id).ToArray(),
                context.GetProperty("trackIds").EnumerateArray().Select(id => id.GetGuid()).ToArray());
            Assert.Equal(3, rig.Coordinator.CurrentQueue.Count);
        }

        [Fact]
        public async Task PlayingAQueuedEntryNextMovesItBeforeTheEntryAfterTheCurrentOne()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var bodies = Answer(handler, rig.Remote.DeviceId, [1, 2, 3], [1, 3, 2]);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.MoveQueueEntryNextAsync(rig.Coordinator.CurrentQueue[2], TestContext.Current.CancellationToken);

            using var operation = Operation(bodies.Single());
            Assert.Equal("Move", operation.RootElement.GetProperty("type").GetString());
            Assert.Equal(EntryId(3), operation.RootElement.GetProperty("entryId").GetGuid());
            Assert.Equal(EntryId(2), operation.RootElement.GetProperty("beforeEntryId").GetGuid());
            Assert.Equal(
                new[] { TrackId(1), TrackId(3), TrackId(2) },
                rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
        }

        [Fact]
        public async Task PlayingTheEntryThatIsAlreadyNextSendsNothing()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var bodies = Answer(handler, rig.Remote.DeviceId, [1, 2], [1, 2]);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.MoveQueueEntryNextAsync(rig.Coordinator.CurrentQueue[1], TestContext.Current.CancellationToken);

            Assert.Empty(bodies);
        }

        [Fact]
        public async Task AddingAQueuedEntryToTheQueueMovesItToTheEnd()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var bodies = Answer(handler, rig.Remote.DeviceId, [1, 2, 3], [1, 3, 2]);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.MoveQueueEntryToEndAsync(rig.Coordinator.CurrentQueue[1], TestContext.Current.CancellationToken);

            using var operation = Operation(bodies.Single());
            Assert.Equal("MoveToEnd", operation.RootElement.GetProperty("type").GetString());
            Assert.Equal(EntryId(2), operation.RootElement.GetProperty("entryId").GetGuid());
            Assert.Equal(TrackId(2), rig.Coordinator.CurrentQueue[^1].Id);
        }

        [Fact]
        public async Task ClearingTheQueueKeepsOnlyTheCurrentEntry()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var bodies = Answer(handler, rig.Remote.DeviceId, [1, 2, 3], [1]);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            await rig.Coordinator.ClearUpcomingQueueAsync(TestContext.Current.CancellationToken);

            Assert.Equal("Clear", OperationType(bodies.Single()));
            Assert.Equal(new[] { TrackId(1) }, rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
            Assert.Equal(TrackId(1), rig.Coordinator.CurrentTrack?.Id);
        }

        [Fact]
        public async Task InsertingWithoutARemoteQueueDoesNothing()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);

            await rig.Coordinator.InsertTracksAsync([CreateRow(1)], PlaybackQueuePlacement.Next, TestContext.Current.CancellationToken);

            Assert.Empty(rig.Coordinator.CurrentQueue);
            Assert.Empty(rig.Playback.PlayedUris);
        }

        // The handler restores a queue that this device plays, then answers every command with the next snapshot.
        static List<string> Answer(
            RemoteQueueHandler handler,
            Guid device,
            IReadOnlyList<int> restoredEntries,
            IReadOnlyList<int> changedEntries)
        {
            var bodies = new List<string>();
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Respond(Snapshot(3, restoredEntries, device));

                bodies.Add(await request.Content!.ReadAsStringAsync(token));

                return Respond(Snapshot(4, changedEntries, device));
            };

            return bodies;
        }

        static PlaybackSnapshot Snapshot(long version, IReadOnlyList<int> entries, Guid? device) => Create(
            version,
            entries,
            1,
            device,
            isPlaying: false,
            positionSeconds: 0,
            positionRevision: 0,
            shuffle: false,
            repeat: PlaybackRepeatMode.Off);

        static JsonDocument Operation(string body)
        {
            using var document = JsonDocument.Parse(body);
            return JsonDocument.Parse(document.RootElement.GetProperty("operation").GetRawText());
        }

        static TrackViewModel CreateRow(int number) => CoordinatorHarness.Row(number, TrackAudioStatus.Completed, 120);
    }
}
