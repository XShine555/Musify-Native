using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.State.Library
{
    sealed record LibraryReadResult(
        IReadOnlyList<Track>? FavoriteTracks,
        Exception? FavoriteTracksError,
        IReadOnlyList<Track>? OwnedTracks,
        Exception? OwnedTracksError,
        IReadOnlyList<PlaylistSummary>? Playlists,
        IReadOnlyList<Exception> PlaylistDetailsErrors,
        Exception? PlaylistEndpointError,
        IReadOnlyList<Album>? Albums,
        Exception? AlbumsError)
    {
        public Exception? ToException(
            bool includeFavorites,
            bool includeOwnedTracks,
            bool includePlaylists,
            bool includeAlbums)
        {
            var errors = new List<Exception>();
            if (includeFavorites && FavoriteTracksError != null)
                errors.Add(FavoriteTracksError);
            if (includeOwnedTracks && OwnedTracksError != null)
                errors.Add(OwnedTracksError);
            if (includePlaylists)
            {
                errors.AddRange(PlaylistDetailsErrors);
                if (PlaylistEndpointError != null)
                    errors.Add(PlaylistEndpointError);
            }

            if (includeAlbums && AlbumsError != null)
                errors.Add(AlbumsError);

            return errors.Count == 0
                ? null
                : new AggregateException("Some of the signed-in library data could not be loaded.", errors);
        }
    }
}
