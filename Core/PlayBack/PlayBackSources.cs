using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    // Each list owner registers its track list once, so playback never depends on the pages that own the lists.
    public sealed class PlayBackSources : IPlayBackSourceProvider
    {
        readonly List<IEnumerable<TrackViewModel>> _registered = [];

        IEnumerable<TrackViewModel>? _openCollectionTracks;

        public IEnumerable<IEnumerable<TrackViewModel>> Sources
        {
            get
            {
                foreach (var tracks in _registered)
                    yield return tracks;

                if (_openCollectionTracks != null)
                    yield return _openCollectionTracks;
            }
        }

        public void Register(IEnumerable<TrackViewModel> tracks) => _registered.Add(tracks);

        // The collection page replaces its list each time another collection is opened; null means none is open.
        public void ShowCollection(IEnumerable<TrackViewModel>? tracks) => _openCollectionTracks = tracks;
    }
}
