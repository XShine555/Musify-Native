using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class PlayBackQueue
    {
        int _currentIndex = -1;

        public BatchedObservableCollection<TrackViewModel> Tracks { get; } = [];

        public TrackViewModel? Current => TrackAt(_currentIndex);

        public TrackViewModel? Upcoming => _currentIndex < 0 ? null : TrackAt(_currentIndex + 1);

        public void ShowSingle(TrackViewModel track)
        {
            _currentIndex = 0;
            Tracks.ReplaceAll([track]);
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
            Tracks.Clear();
        }

        public TrackViewModel? Find(Guid entryId) => TrackAt(IndexOf(entryId));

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
