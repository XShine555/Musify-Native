using Musify.Native.Core.Authentication;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class MemoryLastUserStore : ILastUserStore
    {
        public AuthenticatedUser? User { get; private set; }

        public Task<AuthenticatedUser?> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(User);

        public Task SaveAsync(AuthenticatedUser user, CancellationToken cancellationToken)
        {
            User = user;

            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken)
        {
            User = null;

            return Task.CompletedTask;
        }
    }
}
