using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api.Endpoints
{
    sealed class AlbumsApi(MusifyApiHttp http) : IAlbumsApi
    {
        public Uri GetAlbumCoverUri(Guid albumId, CoverSize size) => http.GetCoverUri("albums", albumId, size);

        public async Task<Page<Album>> SearchAlbumsAsync(
            string? title,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken)
        {
            var result = await http.GetAsync<Page<AlbumSearchItem>>(
                $"albums?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("title", title),
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

            return result.Map(item => item.Album);
        }

        public Task<Album> GetAlbumAsync(Guid albumId, CancellationToken cancellationToken) =>
            http.GetAsync<Album>($"albums/{albumId}", AuthRequirement.Optional, cancellationToken);

        public Task<Page<Album>> GetUserAlbumsAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            http.GetAsync<Page<Album>>(
                $"albums/users/{Uri.EscapeDataString(userId)}?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Page<Track>> GetAlbumTracksAsync(
            Guid albumId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            http.GetAsync<Page<Track>>(
                $"albums/{albumId:D}/tracks?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Album> CreateAlbumAsync(AlbumWriteRequest request, CancellationToken cancellationToken) =>
            http.PostAsync<Album, AlbumWriteRequest>("albums", request, AuthRequirement.Required, cancellationToken);

        public Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken) =>
            http.SendNoContentAsync(
                HttpMethod.Post,
                $"albums/{albumId:D}/tracks/{trackId:D}",
                AuthRequirement.Required,
                cancellationToken);
    }
}
