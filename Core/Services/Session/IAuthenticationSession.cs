using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Services.Session
{
    public interface IAuthenticationSession : IAccessTokenProvider
    {
        AuthenticatedUser? CurrentUser { get; }

        bool IsConfigured { get; }

        event EventHandler? CurrentUserChanged;

        Task SignInAsync(CancellationToken cancellationToken);

        Task SignOutAsync(CancellationToken cancellationToken);

        Task RestoreSessionAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
