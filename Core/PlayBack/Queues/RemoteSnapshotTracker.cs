using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class RemoteSnapshotTracker
    {
        long _version = -1;

        long _positionRevision = -1;

        Guid? _entryId;

        bool _isPlaying;

        public bool IsOutdated(PlayBackSnapshot snapshot) => snapshot.Version <= _version;

        public RemoteSnapshotChange Advance(PlayBackSnapshot snapshot, bool ownsPlayBack)
        {
            var state = snapshot.State;
            var isNewEntry = _entryId != state.CurrentEntryId;
            var isOwnPlayStateChange = !isNewEntry && _isPlaying != state.IsPlaying && ownsPlayBack;
            var isNewPosition = isNewEntry
                || (_positionRevision != state.PositionRevision && !isOwnPlayStateChange);

            _version = snapshot.Version;
            _positionRevision = state.PositionRevision;
            _entryId = state.CurrentEntryId;
            _isPlaying = state.IsPlaying;

            return new RemoteSnapshotChange(isNewEntry, isNewPosition);
        }

        public void Reset()
        {
            _version = -1;
            _positionRevision = -1;
            _entryId = null;
            _isPlaying = false;
        }
    }
}
