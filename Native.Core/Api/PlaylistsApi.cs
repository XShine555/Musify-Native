using Native.Core.Api.Contracts;
using Native.Core.Models;

namespace Native.Core.Api;

/// <summary>Playlist reads and writes, including track and album membership.</summary>
public sealed class PlaylistsApi
{
    private readonly MusifyApiHttp _http;

    internal PlaylistsApi(MusifyApiHttp http) => _http = http;

    public Uri GetPlaylistCoverUri(Guid playlistId, CoverSize size = CoverSize.Medium) => _http.GetCoverUri("playlists", playlistId, size);

    public Task<Page<Playlist>> GetUserPlaylistsAsync(string userId, bool onlyPublic = false, int pageNumber = 1, int pageSize = MusifyApiHttp.DefaultPageSize, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<Playlist>>($"playlists/users/{Uri.EscapeDataString(userId)}?{MusifyApiHttp.BuildQuery(("onlyPublic", onlyPublic ? "true" : null), ("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

    public Task<Playlist> GetPlaylistAsync(Guid playlistId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Playlist>($"playlists/{playlistId:D}", authenticated: false, cancellationToken);

    public Task<Page<Track>> GetPlaylistTracksAsync(Guid playlistId, int pageNumber = 1, int pageSize = MusifyApiHttp.DefaultPageSize, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<Track>>($"playlists/{playlistId:D}/tracks?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

    public Task<Playlist> CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Playlist>("playlists", request, authenticated: true, cancellationToken);

    public Task<Playlist> ChangePlaylistAsync(Guid playlistId, ChangePlaylistRequest request, CancellationToken cancellationToken = default) =>
        _http.PutAsync<Playlist>($"playlists/{playlistId:D}", request, authenticated: true, cancellationToken);

    public Task<Playlist> ChangePlaylistImageAsync(Guid playlistId, ChangePlaylistImageRequest request, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Playlist>($"playlists/{playlistId:D}/image", request, authenticated: true, cancellationToken);

    public Task DeletePlaylistAsync(Guid playlistId, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync($"playlists/{playlistId:D}", authenticated: true, cancellationToken);

    public Task AddTrackToPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken = default) =>
        _http.SendJsonNoContentAsync(HttpMethod.Post, $"playlists/{playlistId:D}/tracks", new AddPlaylistTrackRequest(trackId), authenticated: true, cancellationToken);

    public async Task<int> AddAlbumToPlaylistAsync(Guid playlistId, Guid albumId, CancellationToken cancellationToken = default)
    {
        var result = await _http.ReadAsync<AlbumPlaylistAddResult>(HttpMethod.Post, $"playlists/{playlistId:D}/albums/{albumId:D}",
            authenticated: true, "The Musify API returned an empty album playlist result.", cancellationToken);
        if (result.AddedCount < 0)
            throw new InvalidDataException("The Musify API returned an invalid album playlist result.");
        return result.AddedCount;
    }

    public Task RemoveTrackFromPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync($"playlists/{playlistId:D}/tracks/{trackId:D}", authenticated: true, cancellationToken);
}
