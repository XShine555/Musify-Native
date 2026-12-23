using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Api.Endpoints
{
    public interface IUsersApi
    {
        Task<Page<UserSummary>> SearchUsersAsync(
            string? usernameSearch,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<UserProfile> GetUserProfileAsync(string userId, CancellationToken cancellationToken);

        Task FollowUserAsync(string userId, CancellationToken cancellationToken);

        Task UnfollowUserAsync(string userId, CancellationToken cancellationToken);
    }
}
