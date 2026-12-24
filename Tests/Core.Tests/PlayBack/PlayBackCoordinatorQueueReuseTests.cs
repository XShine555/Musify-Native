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
            var rows = rig.Queue.Tracks.ToArray();
            var changes = new List<NotifyCollectionChangedEventArgs>();
            rig.Queue.Tracks.CollectionChanged += (_, change) => changes.Add(change);

            rig.RemotePlayBack.ApplySnapshot(CreateSnapshot(version: 4, [1, 2], current: 2, isPlaying: true));

            Assert.Empty(changes);
            Assert.Equal(rows, rig.Queue.Tracks);
            Assert.Same(rows[1], rig.NowPlaying.CurrentTrack);
        }

        [Fact]
        public async Task SnapshotThatAddsAndRemovesEntriesReusesTheSurvivingRows()
        {
            await using var rig = await CreateRigAsync([1, 2, 3], current: 1);
            var rows = rig.Queue.Tracks.ToArray();

            rig.RemotePlayBack.ApplySnapshot(CreateSnapshot(version: 4, [1, 3, 4], current: 3, isPlaying: false));

            var queue = rig.Queue.Tracks;
            Assert.Equal(new[] { TrackId(1), TrackId(3), TrackId(4) }, queue.Select(row => row.Id).ToArray());
            Assert.Same(rows[0], queue[0]);
            Assert.Same(rows[2], queue[1]);
            Assert.Equal(queue, rig.Queue.Tracks);
            Assert.Same(queue[1], rig.NowPlaying.CurrentTrack);
        }

        [Fact]
        public async Task SnapshotThatReordersEntriesMovesTheExistingRows()
        {
            await using var rig = await CreateRigAsync([1, 2, 3], current: 1);
            var rows = rig.Queue.Tracks.ToArray();
            var changes = new List<NotifyCollectionChangedEventArgs>();
            rig.Queue.Tracks.CollectionChanged += (_, change) => changes.Add(change);

            rig.RemotePlayBack.ApplySnapshot(CreateSnapshot(version: 4, [3, 1, 2], current: 1, isPlaying: false));

            Assert.Equal(new[] { rows[2], rows[0], rows[1] }, rig.Queue.Tracks);
            Assert.All(changes, change => Assert.Equal(NotifyCollectionChangedAction.Move, change.Action));
            Assert.Equal(rig.Queue.Tracks, rig.Queue.Tracks);
        }

        [Fact]
        public async Task SnapshotWithChangedTrackDataReplacesOnlyThatRow()
        {
            await using var rig = await CreateRigAsync([1, 2], current: 1);
            var rows = rig.Queue.Tracks.ToArray();
            var renamed = CreateSnapshot(version: 4, [1, 2], current: 1, isPlaying: false);
            renamed = renamed with
            {
                Tracks = [renamed.Tracks[0] with { Title = "Renamed" }, renamed.Tracks[1]]
            };

            rig.RemotePlayBack.ApplySnapshot(renamed);

            Assert.NotSame(rows[0], rig.Queue.Tracks[0]);
            Assert.Equal("Renamed", rig.Queue.Tracks[0].Title);
            Assert.Same(rows[1], rig.Queue.Tracks[1]);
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
