using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class PlayBackQueue(IRandomSource random)
    {
        readonly ShuffleOrder _shuffleOrder = new ShuffleOrder(random);

        int _currentIndex = -1;

        public BatchedObservableCollection<TrackViewModel> Tracks { get; } = [];

        public TrackViewModel? Current => TrackAt(_currentIndex);

        public TrackViewModel? Upcoming => _currentIndex < 0 ? null : TrackAt(_currentIndex + 1);

        public void Replace(IReadOnlyList<TrackViewModel> tracks, int startIndex)
        {
            _currentIndex = startIndex;
            _shuffleOrder.Rebuild(tracks.Count, startIndex);
            Tracks.ReplaceAll(tracks);
        }

        public void Show(IReadOnlyList<TrackViewModel> tracks, Guid? currentEntryId)
        {
            var hasKeptRows = tracks.Intersect(Tracks, ReferenceEqualityComparer.Instance).Any();
            if (hasKeptRows)
                Tracks.Reconcile(tracks);
            else
                Tracks.ReplaceAll(tracks);

            _currentIndex = currentEntryId.HasValue ? IndexOf(currentEntryId.Value) : -1;
        }

        public void Clear()
        {
            _currentIndex = -1;
            _shuffleOrder.Clear();
            Tracks.Clear();
        }

        public TrackViewModel? Find(Guid entryId) => TrackAt(IndexOf(entryId));

        public void StartShuffle() => _shuffleOrder.Rebuild(Tracks.Count, _currentIndex);

        public TrackViewModel? MoveNext(bool isShuffle, bool isRepeat)
        {
            var nextIndex = FindNextIndex(isShuffle, isRepeat);
            if (!nextIndex.HasValue)
                return null;

            _currentIndex = nextIndex.Value;

            return Current;
        }

        public TrackViewModel? MovePrevious(bool isShuffle)
        {
            _currentIndex = isShuffle
                ? _shuffleOrder.MovePrevious() ?? _currentIndex
                : Math.Max(0, _currentIndex - 1);

            return Current;
        }

        int? FindNextIndex(bool isShuffle, bool isRepeat)
        {
            if (isShuffle)
                return _shuffleOrder.MoveNext(isRepeat);

            if (_currentIndex < Tracks.Count - 1)
                return _currentIndex + 1;

            return isRepeat ? 0 : null;
        }

        int IndexOf(Guid entryId)
        {
            for (var index = 0; index < Tracks.Count; index++)
            {
                if (Tracks[index].QueueEntryId == entryId)
                    return index;
            }

            return -1;
        }

        TrackViewModel? TrackAt(int index) => index >= 0 && index < Tracks.Count ? Tracks[index] : null;
    }
}
