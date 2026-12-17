using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public interface IAdminCatalogActions
    {
        Task PlaySongAsync(AdminTrack track, CancellationToken cancellationToken);

        Task OpenPlaylistAsync(Guid playlistId, CancellationToken cancellationToken);

        Task OpenAlbumAsync(Guid albumId, CancellationToken cancellationToken);
    }
}
