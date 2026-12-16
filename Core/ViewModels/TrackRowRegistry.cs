using Musify.Native.Core.State.Library;

namespace Musify.Native.Core.ViewModels
{
    // Remembers every track row that is on screen, so a like made anywhere reaches all rows of that track.
    public sealed class TrackRowRegistry
    {
        const int PruneThreshold = 600;

        readonly List<WeakReference<TrackViewModel>> _rows = [];

        public void Add(TrackViewModel row)
        {
            _rows.Add(new WeakReference<TrackViewModel>(row));

            if (_rows.Count > PruneThreshold)
                _rows.RemoveAll(reference => !reference.TryGetTarget(out _));
        }

        public void ApplyLikeState(LibrarySnapshot snapshot)
        {
            foreach (var reference in _rows.ToArray())
            {
                if (reference.TryGetTarget(out var row))
                    row.IsLiked = snapshot.IsLiked(row.Id);
                else
                    _rows.Remove(reference);
            }
        }

        public void SetLikeState(Guid trackId, bool isLiked)
        {
            foreach (var reference in _rows.ToArray())
            {
                if (!reference.TryGetTarget(out var row))
                {
                    _rows.Remove(reference);
                    continue;
                }

                if (row.Id == trackId)
                    row.IsLiked = isLiked;
            }
        }
    }
}
