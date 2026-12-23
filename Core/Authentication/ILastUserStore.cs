using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Authentication
{
    public interface ILastUserStore
    {
        Task<AuthenticatedUser?> LoadAsync(CancellationToken cancellationToken);

        Task SaveAsync(AuthenticatedUser user, CancellationToken cancellationToken);

        Task ClearAsync(CancellationToken cancellationToken);
    }
}
