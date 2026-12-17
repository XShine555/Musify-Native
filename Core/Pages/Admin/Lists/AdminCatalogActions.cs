using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Library;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public sealed class AdminCatalogActions(LibraryViewModel library, IMusifyApi api) : IAdminCatalogActions
    {
        public Task PlaySongAsync(AdminTrack track, CancellationToken cancellationToken)
        {
            // The API has no explicit-content flag on administration songs yet, as in the WebApp.
            var playable = new Track(
                track.Id,
                track.Title,
                track.OwnerName,
                track.AudioStatus,
                track.Duration,
                ListensCount: null,
                track.CreatedAt,
                track.UpdatedAt,
                track.OwnerUserId,
                track.Tags,
                IsExplicit: false)
            {
                CoAuthors = track.CoAuthors
            };

            return library.PlayAsync(library.CreateTrack(playable), cancellationToken);
        }

        public async Task OpenPlaylistAsync(Guid playlistId, CancellationToken cancellationToken)
        {
            var playlist = await api.Playlists.GetPlaylistAsync(playlistId, cancellationToken);
            await library.OpenAsync(
                library.CreatePlaylist(playlist, playlist.TrackCount),
                cancellationToken);
        }

        public async Task OpenAlbumAsync(Guid albumId, CancellationToken cancellationToken)
        {
            var album = await api.Albums.GetAlbumAsync(albumId, cancellationToken);
            await library.OpenAsync(library.CreateAlbum(album), cancellationToken);
        }
    }
}
