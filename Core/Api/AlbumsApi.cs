using System.Globalization;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api
{
    public sealed class AlbumsApi : IAlbumsApi
    {
        readonly MusifyApiHttp _http;

        internal AlbumsApi(MusifyApiHttp http) => _http = http;

        public Uri GetAlbumCoverUri(Guid albumId, CoverSize size) => _http.GetCoverUri("albums", albumId, size);

        public Task<IReadOnlyList<Album>> GetRecentlyListenedAlbumsAsync(int limit, CancellationToken cancellationToken) =>
            _http.GetAsync<IReadOnlyList<Album>>(
                $"albums/recent?{MusifyApiHttp.BuildQuery(("limit", limit.ToString(CultureInfo.InvariantCulture)))}",
                authenticated: true,
                cancellationToken);

        public async Task<Page<Album>> SearchAlbumsAsync(
            string? title,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken)
        {
            var result = await _http.GetAsync<AlbumSearchPage>(
                $"albums?{MusifyApiHttp.BuildQuery(("title", title), ("pageNumber", pageNumber.ToString(CultureInfo.InvariantCulture)), ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)))}",
                authenticated: false,
                cancellationToken);

            return new Page<Album>(
                result.Items.Select(item => item.Album).ToArray(),
                result.PageNumber,
                result.PageSize,
                result.PageCount,
                result.TotalItemCount,
                result.HasPreviousPage,
                result.HasNextPage);
        }

        public Task<Album> GetAlbumAsync(Guid albumId, CancellationToken cancellationToken) =>
            _http.GetAsync<Album>($"albums/{albumId}", authenticated: false, cancellationToken);

        public Task<Page<Album>> GetUserAlbumsAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<Album>>(
                $"albums/users/{Uri.EscapeDataString(userId)}?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString(CultureInfo.InvariantCulture)), ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)))}",
                authenticated: false,
                cancellationToken);

        public Task<Page<Track>> GetAlbumTracksAsync(
            Guid albumId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<Track>>(
                $"albums/{albumId:D}/tracks?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString(CultureInfo.InvariantCulture)), ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)))}",
                authenticated: false,
                cancellationToken);

        public Task<Album> CreateAlbumAsync(AlbumWriteRequest request, CancellationToken cancellationToken) =>
            _http.PostAsync<Album>("albums", request, authenticated: true, cancellationToken);

        public Task<Album> ChangeAlbumAsync(
            Guid albumId,
            ChangeAlbumRequest request,
            CancellationToken cancellationToken) =>
            _http.PutAsync<Album>($"albums/{albumId:D}", request, authenticated: true, cancellationToken);

        public Task<Album> ChangeAlbumImageAsync(
            Guid albumId,
            ChangeAlbumImageRequest request,
            CancellationToken cancellationToken) =>
            _http.PatchAsync<Album>($"albums/{albumId:D}/image", request, authenticated: true, cancellationToken);

        public Task DeleteAlbumAsync(Guid albumId, CancellationToken cancellationToken) =>
            _http.DeleteAsync($"albums/{albumId:D}", authenticated: true, cancellationToken);

        public Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken) =>
            _http.SendNoContentAsync(
                HttpMethod.Post,
                $"albums/{albumId:D}/tracks/{trackId:D}",
                authenticated: true,
                cancellationToken);

        public Task RemoveTrackFromAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken) =>
            _http.DeleteAsync($"albums/{albumId:D}/tracks/{trackId:D}", authenticated: true, cancellationToken);
    }
}
