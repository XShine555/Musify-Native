using System.Net;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api.Endpoints
{
    sealed class PlaylistsApi(MusifyApiHttp http, IAlbumsApi albums) : IPlaylistsApi
    {
        public Uri GetPlaylistCoverUri(Guid playlistId, CoverSize size) => http.GetCoverUri("playlists", playlistId, size);

        public Task<Page<Playlist>> GetUserPlaylistsAsync(
            string userId,
            bool onlyPublic,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            http.GetAsync<Page<Playlist>>(
                $"playlists/users/{Uri.EscapeDataString(userId)}?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("onlyPublic", onlyPublic ? "true" : null),
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Playlist> GetPlaylistAsync(Guid playlistId, CancellationToken cancellationToken) =>
            http.GetAsync<Playlist>($"playlists/{playlistId:D}", AuthRequirement.Optional, cancellationToken);

        public Task<Page<Track>> GetPlaylistTracksAsync(
            Guid playlistId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            http.GetAsync<Page<Track>>(
                $"playlists/{playlistId:D}/tracks?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Playlist> CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken cancellationToken) =>
            http.PostAsync<Playlist, PlaylistWriteRequest>(
                "playlists",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<Playlist> ChangePlaylistAsync(
            Guid playlistId,
            ChangePlaylistRequest request,
            CancellationToken cancellationToken) =>
            http.PutAsync<Playlist, ChangePlaylistRequest>(
                $"playlists/{playlistId:D}",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<Playlist> ChangePlaylistImageAsync(
            Guid playlistId,
            ChangePlaylistImageRequest request,
            CancellationToken cancellationToken) =>
            http.PatchAsync<Playlist, ChangePlaylistImageRequest>(
                $"playlists/{playlistId:D}/image",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task DeletePlaylistAsync(Guid playlistId, CancellationToken cancellationToken) =>
            http.DeleteAsync($"playlists/{playlistId:D}", AuthRequirement.Required, cancellationToken);

        public Task AddTrackToPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken) =>
            TryAddTrackAsync(playlistId, trackId, cancellationToken);

        public async Task<int> AddAlbumToPlaylistAsync(Guid playlistId, Guid albumId, CancellationToken cancellationToken)
        {
            var tracks = await PageCollector.CollectAllAsync(
                (pageNumber, pageSize, token) => albums.GetAlbumTracksAsync(albumId, pageNumber, pageSize, token),
                cancellationToken);

            var addedCount = 0;
            foreach (var track in tracks)
            {
                if (await TryAddTrackAsync(playlistId, track.Id, cancellationToken))
                    addedCount++;
            }

            return addedCount;
        }

        public Task RemoveTrackFromPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken) =>
            http.DeleteAsync(
                $"playlists/{playlistId:D}/tracks/{trackId:D}",
                AuthRequirement.Required,
                cancellationToken);

        Task<bool> TryAddTrackAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken) =>
            http.PostCreatedUnlessConflictAsync(
                $"playlists/{playlistId:D}/tracks", new AddPlaylistTrackRequest(trackId), cancellationToken);
    }
}
