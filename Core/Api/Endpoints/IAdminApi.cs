using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Api.Endpoints
{
    public interface IAdminApi
    {
        Task<AdminOverview> GetOverviewAsync(CancellationToken cancellationToken);

        Task<StorageUsage> GetStorageUsageAsync(CancellationToken cancellationToken);

        Task<Page<AdminTrack>> GetTracksAsync(AdminTrackQuery query, CancellationToken cancellationToken);

        Task<Page<AdminPlaylist>> GetPlaylistsAsync(
            string? search,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken);

        Task<Page<AdminAlbum>> GetAlbumsAsync(
            string? search,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken);

        Task<Page<AdminUser>> GetUsersAsync(
            string? search,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken);

        Task<Page<AdminActivity>> GetActivityAsync(
            string? search,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken);

        Task<AdminCollectionTracks> GetPlaylistTracksAsync(Guid playlistId, CancellationToken cancellationToken);

        Task<AdminCollectionTracks> GetAlbumTracksAsync(Guid albumId, CancellationToken cancellationToken);

        Task<AdminTrack> ChangeTrackAsync(
            Guid trackId,
            AdminChangeTrackRequest request,
            CancellationToken cancellationToken);

        Task<AdminPlaylist> ChangePlaylistAsync(
            Guid playlistId,
            AdminChangePlaylistRequest request,
            CancellationToken cancellationToken);

        Task<AdminAlbum> ChangeAlbumAsync(
            Guid albumId,
            AdminChangeAlbumRequest request,
            CancellationToken cancellationToken);

        Task DeleteTrackAsync(Guid trackId, AdminDeletionRequest request, CancellationToken cancellationToken);

        Task RemoveTrackCoAuthorAsync(
            Guid trackId,
            string userId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken);

        Task RemovePlaylistCoAuthorAsync(
            Guid playlistId,
            string userId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken);

        Task DeletePlaylistAsync(Guid playlistId, AdminDeletionRequest request, CancellationToken cancellationToken);

        Task DeleteAlbumAsync(Guid albumId, AdminDeletionRequest request, CancellationToken cancellationToken);
    }
}
