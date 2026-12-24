using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed class PlayBackSources : IPlayBackSourceProvider
    {
        readonly List<PlayBackSource> _registered = [];

        CollectionViewModel? _openCollection;

        public void Register(PlayBackSourceKind kind, IEnumerable<TrackViewModel> tracks) =>
            _registered.Add(new PlayBackSource(kind, tracks));

        public void ShowCollection(CollectionViewModel? collection) => _openCollection = collection;

        public PlayBackContext FindContext(TrackViewModel track)
        {
            if (_openCollection != null && Contains(_openCollection.Tracks, track))
                return _openCollection.ToPlayBackContext() ?? new TrackPlayBackContext(track.Id);

            var source = _registered.FirstOrDefault(candidate => Contains(candidate.Tracks, track));
            if (source == null)
                return new TrackPlayBackContext(track.Id);

            return source.Kind switch
            {
                PlayBackSourceKind.List => SelectPlayable(source.Tracks, track),
                PlayBackSourceKind.Favorites => new FavoritesPlayBackContext(),
                PlayBackSourceKind.SingleTracks => new TrackPlayBackContext(track.Id),
                _ => throw new InvalidOperationException("The playback source has an unknown kind.")
            };
        }

        static PlayBackContext SelectPlayable(IEnumerable<TrackViewModel> tracks, TrackViewModel track)
        {
            var trackIds = tracks
                .Where(item => item.CanPlay)
                .Select(item => item.Id)
                .Distinct()
                .ToArray();

            return trackIds.Length > 1 && trackIds.Contains(track.Id)
                ? new SelectionPlayBackContext(trackIds)
                : new TrackPlayBackContext(track.Id);
        }

        static bool Contains(IEnumerable<TrackViewModel> tracks, TrackViewModel track) =>
            tracks.Any(candidate => ReferenceEquals(candidate, track));
    }
}
