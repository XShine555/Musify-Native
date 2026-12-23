using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed class PlayBackSources : IPlayBackSourceProvider
    {
        readonly List<PlayBackSource> _registered = [];

        CollectionViewModel? _openCollection;

        public IEnumerable<IEnumerable<TrackViewModel>> Sources
        {
            get
            {
                foreach (var source in _registered)
                    yield return source.Tracks;

                if (_openCollection != null)
                    yield return _openCollection.Tracks;
            }
        }

        public void Register(PlayBackSourceKind kind, IEnumerable<TrackViewModel> tracks) =>
            _registered.Add(new PlayBackSource(kind, tracks));

        public void ShowCollection(CollectionViewModel? collection) => _openCollection = collection;

        public PlayBackContext? FindContext(TrackViewModel track)
        {
            if (_openCollection != null && Contains(_openCollection.Tracks, track))
                return _openCollection.ToPlayBackContext();

            var source = _registered.FirstOrDefault(candidate => Contains(candidate.Tracks, track));
            if (source == null)
                return null;

            return source.Kind switch
            {
                PlayBackSourceKind.List => null,
                PlayBackSourceKind.Favorites => new FavoritesPlayBackContext(),
                PlayBackSourceKind.SingleTracks => new TrackPlayBackContext(track.Id),
                _ => throw new InvalidOperationException("The playback source has an unknown kind.")
            };
        }

        static bool Contains(IEnumerable<TrackViewModel> tracks, TrackViewModel track) =>
            tracks.Any(candidate => ReferenceEquals(candidate, track));
    }
}
