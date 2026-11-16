using Native.Core.Models;

namespace Native.Core.Services;

public interface IAuthenticationSession : IAccessTokenProvider
{
    AuthenticatedUser? CurrentUser { get; }
    bool IsConfigured { get; }
    event EventHandler? CurrentUserChanged;
    Task SignInAsync(CancellationToken cancellationToken = default);
    Task SignOutAsync(CancellationToken cancellationToken = default);
    Task RestoreSessionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
