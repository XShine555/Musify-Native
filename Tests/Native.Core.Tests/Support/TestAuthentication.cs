using Native.Core.Models;
using Native.Core.Services;

namespace Native.Core.Tests.Support;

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

    public Task SignInAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        SetUser(null);
        return Task.CompletedTask;
    }

    public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(CurrentUser is null ? null : "test-token");
}
