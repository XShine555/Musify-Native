using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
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

        public void ShowCollection(IEnumerable<TrackViewModel>? tracks) => _openCollectionTracks = tracks;
    }
}
