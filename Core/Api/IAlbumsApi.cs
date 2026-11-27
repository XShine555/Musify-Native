using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api
{
    public interface IAlbumsApi
    {
        Uri GetAlbumCoverUri(Guid albumId, CoverSize size);

        Task<Album> GetAlbumAsync(Guid albumId, CancellationToken cancellationToken);

        Task<IReadOnlyList<Album>> GetRecentlyListenedAlbumsAsync(
            int limit,
            CancellationToken cancellationToken
        );

        Task<Page<Album>> SearchAlbumsAsync(
            string? title,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<Page<Album>> GetUserAlbumsAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<Page<Track>> GetAlbumTracksAsync(
            Guid albumId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<Album> CreateAlbumAsync(AlbumWriteRequest request, CancellationToken cancellationToken);

        Task<Album> ChangeAlbumAsync(
            Guid albumId,
            ChangeAlbumRequest request,
            CancellationToken cancellationToken
        );

        Task<Album> ChangeAlbumImageAsync(
            Guid albumId,
            ChangeAlbumImageRequest request,
            CancellationToken cancellationToken
        );

        Task DeleteAlbumAsync(Guid albumId, CancellationToken cancellationToken);

        Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken);

        Task RemoveTrackFromAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken);
    }
}
