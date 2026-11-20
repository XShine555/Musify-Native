using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Auth
{
    public sealed class RefreshTokenStore(
        ISecureSessionStore sessionStore,
        NativeAuthOptions options,
        ILogger<RefreshTokenStore> logger)
    {
        public ValueTask<string?> LoadAsync(CancellationToken cancellationToken) =>
            sessionStore.LoadAsync(cancellationToken);

        public async Task SaveAsync(string refreshToken, CancellationToken cancellationToken)
        {
            try
            {
                await sessionStore.SaveAsync(Format(refreshToken), cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("Could not persist the session: {ExceptionType}", exception.GetType().Name);
            }
        }

        public async Task ClearAsync(CancellationToken cancellationToken)
        {
            try
            {
                await sessionStore.ClearAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("Could not clear the stored session: {ExceptionType}", exception.GetType().Name);
            }
        }

        public bool TryGetRefreshToken(string stored, [NotNullWhen(true)] out string? refreshToken)
        {
            refreshToken = null;

            if (string.IsNullOrEmpty(stored))
                return false;

            var parts = stored.Split('\n', 3);

            if (parts.Length != 3 ||
                parts[0] != options.Issuer.AbsoluteUri ||
                parts[1] != options.ClientId ||
                parts[2].Length == 0)
            {
                return false;
            }

            refreshToken = parts[2];
            return true;
        }

        string Format(string refreshToken) =>
            string.Join('\n', options.Issuer.AbsoluteUri, options.ClientId, refreshToken);
    }
}
