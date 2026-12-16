using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Authentication
{
    public sealed class UnconfiguredAuthentication : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser => null;

        public bool IsConfigured => false;

        public event EventHandler? CurrentUserChanged
        {
            add { }
            remove { }
        }

        public Task SignInAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException(
                "Sign-in is not configured. Set Auth:Issuer, Auth:ClientId and Auth:RedirectUri to enable it.");

        public Task SignOutAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>(null);
    }
}
