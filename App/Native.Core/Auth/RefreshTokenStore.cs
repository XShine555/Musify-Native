using System.Diagnostics;
using Native.Core.Services.Authentication;
using Native.Core.Services.Session;

namespace Native.Core.Auth
{
    /// <summary>
    /// Persists the refresh token through the secure session store. The stored value carries the issuer and client ID,
    /// so a changed configuration never redeems another registration's token.
    /// </summary>
    internal sealed class RefreshTokenStore(ISecureSessionStore sessionStore)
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
                Debug.WriteLine($"Musify could not persist the session: {exception.GetType().Name}");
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
                Debug.WriteLine($"Musify could not clear the stored session: {exception.GetType().Name}");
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

        private static string Format(string refreshToken, NativeAuthOptions options) =>
            string.Join('\n', options.Issuer.AbsoluteUri, options.ClientId, refreshToken);
    }
}
