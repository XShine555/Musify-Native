using Native.Core.Models.Users;
using Native.Core.Services.Session;

namespace Native.Core.Tests.Session
{
    internal sealed class FakeAuthenticationSession(AuthenticatedUser? currentUser) : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; private set; } = currentUser;

        public bool IsConfigured => true;

        public Func<CancellationToken, Task>? SignInHandler { get; set; }

        public Func<CancellationToken, Task>? RestoreHandler { get; set; }

        public event EventHandler? CurrentUserChanged;

        public Task SignInAsync(CancellationToken cancellationToken) =>
            SignInHandler?.Invoke(cancellationToken) ?? Task.CompletedTask;

        public Task SignOutAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SetCurrentUser(null);

            return Task.CompletedTask;
        }

        public Task RestoreSessionAsync(CancellationToken cancellationToken) =>
            RestoreHandler?.Invoke(cancellationToken) ?? Task.CompletedTask;

        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>(null);

        public void SetCurrentUser(AuthenticatedUser? user)
        {
            CurrentUser = user;
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
