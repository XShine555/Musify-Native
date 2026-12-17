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

        Task<User> GetUserAsync(string userId, CancellationToken cancellationToken);

        Task<UserProfile> GetUserProfileAsync(string userId, CancellationToken cancellationToken);

        Task<Page<UserSummary>> GetFollowersAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<Page<UserSummary>> GetFollowingAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<bool> IsFollowingAsync(string userId, CancellationToken cancellationToken);

        Task FollowUserAsync(string userId, CancellationToken cancellationToken);

        Task UnfollowUserAsync(string userId, CancellationToken cancellationToken);
    }
}
