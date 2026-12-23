using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Api.Endpoints
{
    sealed class UsersApi(MusifyApiHttp http) : IUsersApi
    {
        public Task<Page<UserSummary>> SearchUsersAsync(
            string? usernameSearch,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            http.GetAsync<Page<UserSummary>>(
                $"users?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("usernameSearch", usernameSearch),
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<UserProfile> GetUserProfileAsync(string userId, CancellationToken cancellationToken) =>
            http.GetAsync<UserProfile>(
                $"users/{Uri.EscapeDataString(userId)}/profile",
                AuthRequirement.Optional,
                cancellationToken);

        public Task FollowUserAsync(string userId, CancellationToken cancellationToken) =>
            http.SendNoContentAsync(
                HttpMethod.Post,
                $"users/{Uri.EscapeDataString(userId)}/follow",
                AuthRequirement.Required,
                cancellationToken);

        public Task UnfollowUserAsync(string userId, CancellationToken cancellationToken) =>
            http.DeleteAsync(
                $"users/{Uri.EscapeDataString(userId)}/follow",
                AuthRequirement.Required,
                cancellationToken);
    }
}
