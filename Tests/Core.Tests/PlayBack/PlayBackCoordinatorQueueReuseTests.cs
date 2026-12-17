using System.Collections.Specialized;
using Musify.Native.Core.Models.PlayBack;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorQueueReuseTests
    {
        static readonly Guid _otherDevice = Guid.Parse("0d000000-0000-0000-0000-000000000001");

        [Fact]
        public async Task SnapshotWithUnchangedEntriesKeepsTheRowsAndRaisesNoQueueEvents()
        {
            await using var rig = await CreateRigAsync([1, 2], current: 2);
            var rows = rig.Coordinator.Queue.ToArray();
            var changes = new List<NotifyCollectionChangedEventArgs>();
            rig.Coordinator.Queue.CollectionChanged += (_, change) => changes.Add(change);

            rig.Coordinator.ApplyRemoteSnapshot(CreateSnapshot(version: 4, [1, 2], current: 2, isPlaying: true));

            Assert.Empty(changes);
            Assert.Equal(rows, rig.Coordinator.Queue);
            Assert.Same(rows[1], rig.Coordinator.CurrentTrack);
        }

        [Fact]
        public async Task SnapshotThatAddsAndRemovesEntriesReusesTheSurvivingRows()
        {
            await using var rig = await CreateRigAsync([1, 2, 3], current: 1);
            var rows = rig.Coordinator.Queue.ToArray();

            rig.Coordinator.ApplyRemoteSnapshot(CreateSnapshot(version: 4, [1, 3, 4], current: 3, isPlaying: false));

            var queue = rig.Coordinator.Queue;
            Assert.Equal(new[] { TrackId(1), TrackId(3), TrackId(4) }, queue.Select(row => row.Id).ToArray());
            Assert.Same(rows[0], queue[0]);
            Assert.Same(rows[2], queue[1]);
            Assert.Equal(queue, rig.Coordinator.CurrentQueue);
            Assert.Same(queue[1], rig.Coordinator.CurrentTrack);
        }

        [Fact]
        public async Task SnapshotThatReordersEntriesMovesTheExistingRows()
        {
            await using var rig = await CreateRigAsync([1, 2, 3], current: 1);
            var rows = rig.Coordinator.Queue.ToArray();
            var changes = new List<NotifyCollectionChangedEventArgs>();
            rig.Coordinator.Queue.CollectionChanged += (_, change) => changes.Add(change);

            rig.Coordinator.ApplyRemoteSnapshot(CreateSnapshot(version: 4, [3, 1, 2], current: 1, isPlaying: false));

            Assert.Equal(new[] { rows[2], rows[0], rows[1] }, rig.Coordinator.Queue);
            Assert.All(changes, change => Assert.Equal(NotifyCollectionChangedAction.Move, change.Action));
            Assert.Equal(rig.Coordinator.Queue, rig.Coordinator.CurrentQueue);
        }

        [Fact]
        public async Task SnapshotWithChangedTrackDataReplacesOnlyThatRow()
        {
            await using var rig = await CreateRigAsync([1, 2], current: 1);
            var rows = rig.Coordinator.Queue.ToArray();
            var renamed = CreateSnapshot(version: 4, [1, 2], current: 1, isPlaying: false);
            renamed = renamed with
            {
                Tracks = [renamed.Tracks[0] with { Title = "Renamed" }, renamed.Tracks[1]]
            };

            rig.Coordinator.ApplyRemoteSnapshot(renamed);

            Assert.NotSame(rows[0], rig.Coordinator.Queue[0]);
            Assert.Equal("Renamed", rig.Coordinator.Queue[0].Title);
            Assert.Same(rows[1], rig.Coordinator.Queue[1]);
        }

        static async Task<CoordinatorRig> CreateRigAsync(IReadOnlyList<int> entries, int current)
        {
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(
                    Respond(CreateSnapshot(version: 3, entries, current, isPlaying: false))),
            };
            var rig = CoordinatorRig.Create(
                queueHandler: handler,
                signedIn: true,
                dispatcher: null,
                server: null);
            await rig.Remote.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            return rig;
        }

        static PlayBackSnapshot CreateSnapshot(long version, IReadOnlyList<int> entries, int current, bool isPlaying) =>
            Create(
                version,
                entries,
                current,
                _otherDevice,
                isPlaying,
                positionSeconds: 0,
                positionRevision: 0,
                shuffle: false,
                repeat: PlayBackRepeatMode.Off);
    }
}
