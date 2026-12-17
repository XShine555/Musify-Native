using System.Net;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api.Endpoints
{
    public sealed class PlaylistsApi : IPlaylistsApi
    {
        readonly MusifyApiHttp _http;

        readonly IAlbumsApi _albums;

        internal PlaylistsApi(MusifyApiHttp http, IAlbumsApi albums)
        {
            _http = http;
            _albums = albums;
        }

        public Uri GetPlaylistCoverUri(Guid playlistId, CoverSize size) => _http.GetCoverUri("playlists", playlistId, size);

        public Task<Page<Playlist>> GetUserPlaylistsAsync(
            string userId,
            bool onlyPublic,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<Playlist>>(
                $"playlists/users/{Uri.EscapeDataString(userId)}?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("onlyPublic", onlyPublic ? "true" : null),
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Playlist> GetPlaylistAsync(Guid playlistId, CancellationToken cancellationToken) =>
            _http.GetAsync<Playlist>($"playlists/{playlistId:D}", AuthRequirement.Optional, cancellationToken);

        public Task<Page<Track>> GetPlaylistTracksAsync(
            Guid playlistId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<Track>>(
                $"playlists/{playlistId:D}/tracks?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Playlist> CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken cancellationToken) =>
            _http.PostAsync<Playlist, PlaylistWriteRequest>(
                "playlists",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<Playlist> ChangePlaylistAsync(
            Guid playlistId,
            ChangePlaylistRequest request,
            CancellationToken cancellationToken) =>
            _http.PutAsync<Playlist, ChangePlaylistRequest>(
                $"playlists/{playlistId:D}",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<Playlist> ChangePlaylistImageAsync(
            Guid playlistId,
            ChangePlaylistImageRequest request,
            CancellationToken cancellationToken) =>
            _http.PatchAsync<Playlist, ChangePlaylistImageRequest>(
                $"playlists/{playlistId:D}/image",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task DeletePlaylistAsync(Guid playlistId, CancellationToken cancellationToken) =>
            _http.DeleteAsync($"playlists/{playlistId:D}", AuthRequirement.Required, cancellationToken);

        public Task AddTrackToPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken) =>
            TryAddTrackAsync(playlistId, trackId, cancellationToken);

        public async Task<int> AddAlbumToPlaylistAsync(Guid playlistId, Guid albumId, CancellationToken cancellationToken)
        {
            var trackIds = new List<Guid>();
            const int maximumPages = 1000;
            for (var pageNumber = 1; pageNumber <= maximumPages; pageNumber++)
            {
                var page = await _albums.GetAlbumTracksAsync(
                    albumId, pageNumber, MusifyApiHttp.DefaultPageSize, cancellationToken);
                if (page.PageNumber != pageNumber || (page.HasNextPage && page.Items.Count == 0))
                    throw new InvalidDataException("The Musify API returned an invalid album tracks page.");

                trackIds.AddRange(page.Items.Select(track => track.Id));
                if (!page.HasNextPage)
                    break;
                if (pageNumber == maximumPages)
                    throw new InvalidDataException("The Musify API returned more than 1000 album tracks pages.");
            }

            var addedCount = 0;
            foreach (var trackId in trackIds)
            {
                if (await TryAddTrackAsync(playlistId, trackId, cancellationToken))
                    addedCount++;
            }

            return addedCount;
        }

        public Task RemoveTrackFromPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken) =>
            _http.DeleteAsync(
                $"playlists/{playlistId:D}/tracks/{trackId:D}",
                AuthRequirement.Required,
                cancellationToken);

        Task<bool> TryAddTrackAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken) =>
            _http.PostCreatedUnlessConflictAsync(
                $"playlists/{playlistId:D}/tracks", new AddPlaylistTrackRequest(trackId), cancellationToken);
    }
}
