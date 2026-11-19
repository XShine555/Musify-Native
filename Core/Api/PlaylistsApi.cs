using System.Globalization;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api
{
    /// <summary>Playlist reads and writes, including track and album membership.</summary>
    public sealed class PlaylistsApi
    {
        readonly MusifyApiHttp _http;

        internal PlaylistsApi(MusifyApiHttp http) => _http = http;

        public Uri GetPlaylistCoverUri(Guid playlistId, CoverSize size) => _http.GetCoverUri("playlists", playlistId, size);

        public Task<Page<Playlist>> GetUserPlaylistsAsync(
            string userId,
            bool onlyPublic,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<Playlist>>(
                $"playlists/users/{Uri.EscapeDataString(userId)}?{MusifyApiHttp.BuildQuery(("onlyPublic", onlyPublic ? "true" : null), ("pageNumber", pageNumber.ToString(CultureInfo.InvariantCulture)), ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)))}",
                authenticated: false,
                cancellationToken);

        public Task<Playlist> GetPlaylistAsync(Guid playlistId, CancellationToken cancellationToken) =>
            _http.GetAsync<Playlist>($"playlists/{playlistId:D}", authenticated: false, cancellationToken);

        public Task<Page<Track>> GetPlaylistTracksAsync(
            Guid playlistId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<Track>>(
                $"playlists/{playlistId:D}/tracks?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString(CultureInfo.InvariantCulture)), ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)))}",
                authenticated: false,
                cancellationToken);

        public Task<Playlist> CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken cancellationToken) =>
            _http.PostAsync<Playlist>("playlists", request, authenticated: true, cancellationToken);

        public Task<Playlist> ChangePlaylistAsync(
            Guid playlistId,
            ChangePlaylistRequest request,
            CancellationToken cancellationToken) =>
            _http.PutAsync<Playlist>($"playlists/{playlistId:D}", request, authenticated: true, cancellationToken);

        public Task<Playlist> ChangePlaylistImageAsync(
            Guid playlistId,
            ChangePlaylistImageRequest request,
            CancellationToken cancellationToken) =>
            _http.PatchAsync<Playlist>($"playlists/{playlistId:D}/image", request, authenticated: true, cancellationToken);

        public Task DeletePlaylistAsync(Guid playlistId, CancellationToken cancellationToken) =>
            _http.DeleteAsync($"playlists/{playlistId:D}", authenticated: true, cancellationToken);

        public Task AddTrackToPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken) =>
            _http.SendJsonNoContentAsync(
                HttpMethod.Post,
                $"playlists/{playlistId:D}/tracks",
                new AddPlaylistTrackRequest(trackId),
                authenticated: true,
                cancellationToken);

        public async Task<int> AddAlbumToPlaylistAsync(Guid playlistId, Guid albumId, CancellationToken cancellationToken)
        {
            var result = await _http.ReadAsync<AlbumPlaylistAddResult>(
                HttpMethod.Post,
                $"playlists/{playlistId:D}/albums/{albumId:D}",
                authenticated: true,
                "The Musify API returned an empty album playlist result.",
                cancellationToken);

            if (result.AddedCount < 0)
                throw new InvalidDataException("The Musify API returned an invalid album playlist result.");

            return result.AddedCount;
        }

        public Task RemoveTrackFromPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken) =>
            _http.DeleteAsync($"playlists/{playlistId:D}/tracks/{trackId:D}", authenticated: true, cancellationToken);
    }
}
