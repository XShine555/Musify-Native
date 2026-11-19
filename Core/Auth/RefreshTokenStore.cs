using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Auth
{
    /// <summary>
    /// Persists the refresh token through the secure session store. The stored value carries the issuer and client ID,
    /// so a changed configuration never redeems another registration's token.
    /// </summary>
    sealed class RefreshTokenStore(ISecureSessionStore sessionStore, ILogger logger)
    {
        public ValueTask<string?> LoadAsync(CancellationToken cancellationToken) =>
            sessionStore.LoadAsync(cancellationToken);

        public async Task SaveAsync(string refreshToken, NativeAuthOptions options)
        {
            try
            {
                await sessionStore.SaveAsync(Format(refreshToken, options), cancellationToken: CancellationToken.None);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("Could not persist the session: {ExceptionType}", exception.GetType().Name);
            }
        }

        public async Task ClearAsync()
        {
            try
            {
                await sessionStore.ClearAsync(cancellationToken: CancellationToken.None);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("Could not clear the stored session: {ExceptionType}", exception.GetType().Name);
            }
        }

        /// <summary>Returns the refresh token when the stored value belongs to the current issuer and client, otherwise null.</summary>
        public static string? ReadRefreshToken(string? stored, NativeAuthOptions options)
        {
            if (string.IsNullOrEmpty(stored))
            {
                return null;
            }

            var parts = stored.Split('\n', 3);

            return parts.Length == 3
                && parts[0] == options.Issuer.AbsoluteUri
                && parts[1] == options.ClientId
                && parts[2].Length > 0
                    ? parts[2]
                    : null;
        }

        static string Format(string refreshToken, NativeAuthOptions options) =>
            string.Join('\n', options.Issuer.AbsoluteUri, options.ClientId, refreshToken);
    }
}
