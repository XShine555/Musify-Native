using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api.Endpoints
{
    public interface IAlbumsApi
    {
        Uri GetAlbumCoverUri(Guid albumId, CoverSize size);

        Task<Album> GetAlbumAsync(Guid albumId, CancellationToken cancellationToken);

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

        Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken);
    }
}
