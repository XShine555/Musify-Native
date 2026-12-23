using Musify.Native.Core.State.Library;

namespace Musify.Native.Core.ViewModels
{
    public sealed class TrackRowRegistry
    {
        const int MinimumPruneThreshold = 512;

        readonly List<WeakReference<TrackViewModel>> _rows = [];

        int _pruneThreshold = MinimumPruneThreshold;

        public void Add(TrackViewModel row)
        {
            if (_rows.Count >= _pruneThreshold)
            {
                _rows.RemoveAll(reference => !reference.TryGetTarget(out _));
                _pruneThreshold = Math.Max(MinimumPruneThreshold, _rows.Count * 2);
            }

            _rows.Add(new WeakReference<TrackViewModel>(row));
        }

        public void ApplyLikeState(LibrarySnapshot snapshot)
        {
            foreach (var row in LiveRows())
                row.IsLiked = snapshot.IsLiked(row.Id);
        }

        public void SetLikeState(Guid trackId, bool isLiked)
        {
            foreach (var row in LiveRows())
            {
                if (row.Id == trackId)
                    row.IsLiked = isLiked;
            }
        }

        List<TrackViewModel> LiveRows()
        {
            var live = new List<TrackViewModel>(_rows.Count);
            foreach (var reference in _rows)
            {
                if (reference.TryGetTarget(out var row))
                    live.Add(row);
            }

            return live;
        }
    }
}
