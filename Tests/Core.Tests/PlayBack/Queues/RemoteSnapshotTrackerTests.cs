using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack.Queues;

namespace Musify.Native.Core.Tests.PlayBack.Queues
{
    public sealed class RemoteSnapshotTrackerTests
    {
        static readonly Guid _entry = Guid.NewGuid();

        [Fact]
        public void AnEqualOrOlderVersionIsOutdated()
        {
            var tracker = new RemoteSnapshotTracker();
            tracker.Advance(Snapshot(version: 3, revision: 0, isPlaying: true), ownsPlayBack: false);

            Assert.True(tracker.IsOutdated(Snapshot(version: 3, revision: 1, isPlaying: true)));
            Assert.False(tracker.IsOutdated(Snapshot(version: 4, revision: 0, isPlaying: true)));
        }

        [Fact]
        public void PausingOnThisDeviceDoesNotMoveThePosition()
        {
            var tracker = new RemoteSnapshotTracker();
            tracker.Advance(Snapshot(version: 1, revision: 0, isPlaying: true), ownsPlayBack: true);

            var change = tracker.Advance(Snapshot(version: 2, revision: 1, isPlaying: false), ownsPlayBack: true);

            Assert.False(change.IsNewEntry);
            Assert.False(change.IsNewPosition);
        }

        [Fact]
        public void PausingOnAnotherDeviceMovesThePosition()
        {
            var tracker = new RemoteSnapshotTracker();
            tracker.Advance(Snapshot(version: 1, revision: 0, isPlaying: true), ownsPlayBack: false);

            var change = tracker.Advance(Snapshot(version: 2, revision: 1, isPlaying: false), ownsPlayBack: false);

            Assert.True(change.IsNewPosition);
        }

        static PlayBackSnapshot Snapshot(long version, long revision, bool isPlaying) => new PlayBackSnapshot(
            version,
            new PlayBackState(
                Items: [],
                _entry,
                Context: null,
                Shuffle: false,
                PlayBackRepeatMode.Off,
                ActiveDeviceId: null,
                UpdatedAt: null,
                PositionSeconds: 0,
                revision,
                isPlaying),
            Tracks: []);
    }
}
