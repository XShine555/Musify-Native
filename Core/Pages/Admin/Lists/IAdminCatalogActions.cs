using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    // What clicking an administration row does: songs play, playlists and albums open as any listener sees them.
    public interface IAdminCatalogActions
    {
        Task PlaySongAsync(AdminTrack track, CancellationToken cancellationToken);

        Task OpenPlaylistAsync(Guid playlistId, CancellationToken cancellationToken);

        Task OpenAlbumAsync(Guid albumId, CancellationToken cancellationToken);
    }
}
