using Native.Core.Api.Contracts;
using Native.Core.Models;

namespace Native.Core.Api;

/// <summary>Album search and reads, album writes, and album track membership.</summary>
public sealed class AlbumsApi
{
    private readonly MusifyApiHttp _http;

    internal AlbumsApi(MusifyApiHttp http) => _http = http;

    public Uri GetAlbumCoverUri(Guid albumId, CoverSize size = CoverSize.Medium) => _http.GetCoverUri("albums", albumId, size);

    public Task<IReadOnlyList<Album>> GetRecentlyListenedAlbumsAsync(int limit = 12, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IReadOnlyList<Album>>($"albums/recent?{MusifyApiHttp.BuildQuery(("limit", limit.ToString()))}", authenticated: true, cancellationToken);

    public async Task<Page<Album>> SearchAlbumsAsync(string? title, int pageNumber = 1, int pageSize = MusifyApiHttp.DefaultPageSize, CancellationToken cancellationToken = default)
    {
        var result = await _http.GetAsync<AlbumSearchPage>($"albums?{MusifyApiHttp.BuildQuery(("title", title), ("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);
        return new Page<Album>(result.Items.Select(item => item.Album).ToArray(), result.PageNumber, result.PageSize, result.PageCount, result.TotalItemCount, result.HasPreviousPage, result.HasNextPage);
    }

    public Task<Page<Album>> GetUserAlbumsAsync(string userId, int pageNumber = 1, int pageSize = MusifyApiHttp.DefaultPageSize, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<Album>>($"albums/users/{Uri.EscapeDataString(userId)}?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

    public Task<Page<Track>> GetAlbumTracksAsync(Guid albumId, int pageNumber = 1, int pageSize = MusifyApiHttp.DefaultPageSize, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<Track>>($"albums/{albumId:D}/tracks?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

    public Task<Album> CreateAlbumAsync(AlbumWriteRequest request, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Album>("albums", request, authenticated: true, cancellationToken);

    public Task<Album> ChangeAlbumAsync(Guid albumId, ChangeAlbumRequest request, CancellationToken cancellationToken = default) =>
        _http.PutAsync<Album>($"albums/{albumId:D}", request, authenticated: true, cancellationToken);

    public Task<Album> ChangeAlbumImageAsync(Guid albumId, ChangeAlbumImageRequest request, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Album>($"albums/{albumId:D}/image", request, authenticated: true, cancellationToken);

    public Task DeleteAlbumAsync(Guid albumId, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync($"albums/{albumId:D}", authenticated: true, cancellationToken);

    public Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken = default) =>
        _http.SendNoContentAsync(HttpMethod.Post, $"albums/{albumId:D}/tracks/{trackId:D}", authenticated: true, cancellationToken);

    public Task RemoveTrackFromAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync($"albums/{albumId:D}/tracks/{trackId:D}", authenticated: true, cancellationToken);
}
