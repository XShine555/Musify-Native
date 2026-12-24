using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public sealed class AdminCatalogActions(
        IMusifyApi api,
        ILibraryPlayBack playBack,
        ITrackViewModelFactory trackRows,
        ICollectionViewModelFactory collectionRows,
        ICollectionActions collections) : IAdminCatalogActions
    {
        public Task PlaySongAsync(AdminTrack track, CancellationToken cancellationToken)
        {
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

            return playBack.PlayTrackAsync(trackRows.CreateTrack(playable), cancellationToken);
        }

        public async Task OpenPlaylistAsync(Guid playlistId, CancellationToken cancellationToken)
        {
            var playlist = await api.Playlists.GetPlaylistAsync(playlistId, cancellationToken);
            await collections.OpenAsync(
                collectionRows.CreatePlaylist(playlist, playlist.TrackCount),
                cancellationToken);
        }

        public async Task OpenAlbumAsync(Guid albumId, CancellationToken cancellationToken)
        {
            var album = await api.Albums.GetAlbumAsync(albumId, cancellationToken);
            await collections.OpenAsync(collectionRows.CreateAlbum(album), cancellationToken);
        }
    }
}
