using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Api.Endpoints
{
    public sealed class AdminApi : IAdminApi
    {
        readonly MusifyApiHttp _http;

        internal AdminApi(MusifyApiHttp http) => _http = http;

        public Task<AdminOverview> GetOverviewAsync(CancellationToken cancellationToken) =>
            _http.GetAsync<AdminOverview>("admin/overview", AuthRequirement.Required, cancellationToken);

        public Task<StorageUsage> GetStorageUsageAsync(CancellationToken cancellationToken) =>
            _http.GetAsync<StorageUsage>("admin/storage", AuthRequirement.Required, cancellationToken);

        public Task<Page<AdminTrack>> GetTracksAsync(AdminTrackQuery query, CancellationToken cancellationToken)
        {
            // ownerUserId repeats once per owner, as the API binds it to a list.
            QueryParameter[] parameters =
            [
                new QueryParameter("search", query.Search),
                .. query.OwnerUserIds.Select(ownerUserId => new QueryParameter("ownerUserId", ownerUserId)),
                new QueryParameter("genre", query.Genre),
                new QueryParameter("status", query.Status.HasValue ? FormatStatus(query.Status.Value) : null),
                new QueryParameter("pageNumber", query.PageNumber),
                new QueryParameter("pageSize", query.PageSize)
            ];
            return _http.GetAsync<Page<AdminTrack>>(
                $"admin/tracks?{MusifyApiHttp.BuildQuery(parameters)}",
                AuthRequirement.Required,
                cancellationToken);
        }

        public Task<Page<AdminPlaylist>> GetPlaylistsAsync(
            string? search,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<AdminPlaylist>>(
                ListPath("admin/playlists", search, pageNumber, pageSize),
                AuthRequirement.Required,
                cancellationToken);

        public Task<Page<AdminAlbum>> GetAlbumsAsync(
            string? search,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<AdminAlbum>>(
                ListPath("admin/albums", search, pageNumber, pageSize),
                AuthRequirement.Required,
                cancellationToken);

        public Task<Page<AdminUser>> GetUsersAsync(
            string? search,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<AdminUser>>(
                ListPath("admin/users", search, pageNumber, pageSize),
                AuthRequirement.Required,
                cancellationToken);

        public Task<Page<AdminActivity>> GetActivityAsync(
            string? search,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<AdminActivity>>(
                ListPath("admin/activity", search, pageNumber, pageSize),
                AuthRequirement.Required,
                cancellationToken);

        public Task<AdminCollectionTracks> GetPlaylistTracksAsync(Guid playlistId, CancellationToken cancellationToken) =>
            _http.GetAsync<AdminCollectionTracks>(
                $"admin/playlists/{playlistId}/tracks",
                AuthRequirement.Required,
                cancellationToken);

        public Task<AdminCollectionTracks> GetAlbumTracksAsync(Guid albumId, CancellationToken cancellationToken) =>
            _http.GetAsync<AdminCollectionTracks>(
                $"admin/albums/{albumId}/tracks",
                AuthRequirement.Required,
                cancellationToken);

        public Task<AdminTrack> ChangeTrackAsync(
            Guid trackId,
            AdminChangeTrackRequest request,
            CancellationToken cancellationToken) =>
            _http.PutAsync<AdminTrack, AdminChangeTrackRequest>(
                $"admin/tracks/{trackId}",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<AdminPlaylist> ChangePlaylistAsync(
            Guid playlistId,
            AdminChangePlaylistRequest request,
            CancellationToken cancellationToken) =>
            _http.PutAsync<AdminPlaylist, AdminChangePlaylistRequest>(
                $"admin/playlists/{playlistId}",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<AdminAlbum> ChangeAlbumAsync(
            Guid albumId,
            AdminChangeAlbumRequest request,
            CancellationToken cancellationToken) =>
            _http.PutAsync<AdminAlbum, AdminChangeAlbumRequest>(
                $"admin/albums/{albumId}",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task DeleteTrackAsync(Guid trackId, AdminDeletionRequest request, CancellationToken cancellationToken) =>
            DeleteAsync($"admin/tracks/{trackId}/deletion", request, cancellationToken);

        public Task RemoveTrackCoAuthorAsync(
            Guid trackId,
            string userId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken) =>
            DeleteAsync($"admin/tracks/{trackId}/co-authors/{Uri.EscapeDataString(userId)}/removal", request, cancellationToken);

        public Task RemovePlaylistCoAuthorAsync(
            Guid playlistId,
            string userId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken) =>
            DeleteAsync($"admin/playlists/{playlistId}/co-authors/{Uri.EscapeDataString(userId)}/removal", request, cancellationToken);

        public Task DeletePlaylistAsync(Guid playlistId, AdminDeletionRequest request, CancellationToken cancellationToken) =>
            DeleteAsync($"admin/playlists/{playlistId}/deletion", request, cancellationToken);

        public Task DeleteAlbumAsync(Guid albumId, AdminDeletionRequest request, CancellationToken cancellationToken) =>
            DeleteAsync($"admin/albums/{albumId}/deletion", request, cancellationToken);

        // Administration deletions are POSTs because they carry the reason recorded in the activity log.
        Task DeleteAsync(string path, AdminDeletionRequest request, CancellationToken cancellationToken) =>
            _http.SendJsonNoContentAsync(HttpMethod.Post, path, request, AuthRequirement.Required, cancellationToken);

        static string ListPath(string resource, string? search, int pageNumber, int pageSize)
        {
            var query = MusifyApiHttp.BuildQuery(
                new QueryParameter("search", search),
                new QueryParameter("pageNumber", pageNumber),
                new QueryParameter("pageSize", pageSize));

            return $"{resource}?{query}";
        }

        static string FormatStatus(AdminTrackPublicationStatus status) => status switch
        {
            AdminTrackPublicationStatus.Published => "Published",
            AdminTrackPublicationStatus.Draft => "Draft",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown publication status.")
        };
    }
}
