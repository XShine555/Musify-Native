using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public static class CollectionPlayBackContext
    {
        public static PlayBackContext? ToPlayBackContext(this CollectionViewModel collection)
        {
            if (collection.Playlist != null)
                return new PlaylistPlayBackContext(collection.Playlist.Id);

            if (collection.Album != null)
                return new AlbumPlayBackContext(collection.Album.Id);

            if (collection.Mix != null)
                return new MixPlayBackContext(collection.Mix.Id);

            var trackIds = collection.Tracks
                .Where(track => track.CanPlay)
                .Select(track => track.Id)
                .ToArray();

            return trackIds.Length == 0 ? null : new SelectionPlayBackContext(trackIds);
        }
    }
}
