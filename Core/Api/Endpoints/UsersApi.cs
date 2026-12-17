using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Api.Endpoints
{
    public sealed class UsersApi : IUsersApi
    {
        readonly MusifyApiHttp _http;

        internal UsersApi(MusifyApiHttp http) => _http = http;

        public Task<Page<UserSummary>> SearchUsersAsync(
            string? usernameSearch,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<UserSummary>>(
                $"users?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("usernameSearch", usernameSearch),
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<User> GetUserAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<User>($"users/{Uri.EscapeDataString(userId)}", AuthRequirement.Optional, cancellationToken);

        public Task<UserProfile> GetUserProfileAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<UserProfile>(
                $"users/{Uri.EscapeDataString(userId)}/profile",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Page<UserSummary>> GetFollowersAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<UserSummary>>(
                $"users/{Uri.EscapeDataString(userId)}/followers?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Page<UserSummary>> GetFollowingAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            _http.GetAsync<Page<UserSummary>>(
                $"users/{Uri.EscapeDataString(userId)}/following?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<bool> IsFollowingAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<bool>(
                $"users/{Uri.EscapeDataString(userId)}/is-following",
                AuthRequirement.Required,
                cancellationToken);

        public Task FollowUserAsync(string userId, CancellationToken cancellationToken) =>
            _http.SendNoContentAsync(
                HttpMethod.Post,
                $"users/{Uri.EscapeDataString(userId)}/follow",
                AuthRequirement.Required,
                cancellationToken);

        public Task UnfollowUserAsync(string userId, CancellationToken cancellationToken) =>
            _http.DeleteAsync(
                $"users/{Uri.EscapeDataString(userId)}/follow",
                AuthRequirement.Required,
                cancellationToken);
    }
}
