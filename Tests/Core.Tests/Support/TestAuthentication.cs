using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class TestAuthentication(AuthenticatedUser? user) : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; private set; } = user;

        public bool IsConfigured => true;

        public event EventHandler? CurrentUserChanged;

        public void SetUser(AuthenticatedUser? value)
        {
            CurrentUser = value;
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        public Task SignInAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SignOutAsync(CancellationToken cancellationToken)
        {
            SetUser(null);

            return Task.CompletedTask;
        }

        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(CurrentUser == null ? null : "test-token");
    }
}
