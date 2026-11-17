using Native.Core.Models;
using Native.Core.Services;

namespace Native.Core.Tests.Session;

internal sealed class FakeAuthenticationSession(AuthenticatedUser? currentUser) : IAuthenticationSession
{
    public AuthenticatedUser? CurrentUser { get; private set; } = currentUser;
    public bool IsConfigured => true;
    public Func<CancellationToken, Task>? SignInHandler { get; set; }
    public Func<CancellationToken, Task>? RestoreHandler { get; set; }
    public event EventHandler? CurrentUserChanged;

    public Task SignInAsync(CancellationToken cancellationToken = default) =>
        SignInHandler?.Invoke(cancellationToken) ?? Task.CompletedTask;

    public Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SetCurrentUser(null);
        return Task.CompletedTask;
    }

    public Task RestoreSessionAsync(CancellationToken cancellationToken = default) =>
        RestoreHandler?.Invoke(cancellationToken) ?? Task.CompletedTask;

    public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<string?>(null);

    public void SetCurrentUser(AuthenticatedUser? user)
    {
        CurrentUser = user;
        CurrentUserChanged?.Invoke(this, EventArgs.Empty);
    }
}
