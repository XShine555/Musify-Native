using System.Security.Cryptography;
using System.Text;

namespace Native.Core.Auth
{
    /// <summary>Validates the redirect that the identity provider sends back after sign-in.</summary>
    internal static class AuthorizationCallback
    {
        public static bool IsRedirect(Uri callbackUri, Uri redirectUri) =>
            string.Equals(callbackUri.Scheme, redirectUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(callbackUri.Host, redirectUri.Host, StringComparison.OrdinalIgnoreCase) &&
            callbackUri.Port == redirectUri.Port &&
            string.Equals(
                callbackUri.AbsolutePath.TrimEnd('/'),
                redirectUri.AbsolutePath.TrimEnd('/'),
                StringComparison.Ordinal);

        /// <summary>Checks the returned state against the pending request and returns the authorization code.</summary>
        public static string ReadAuthorizationCode(Uri callbackUri, string expectedState)
        {
            var query = ParseQuery(callbackUri.Query);

            if (!query.TryGetValue("state", out var state)
                || !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(state),
                    Encoding.UTF8.GetBytes(expectedState)))
            {
                throw new InvalidOperationException("The OIDC callback state was invalid.");
            }

            if (query.TryGetValue("error", out var errorCode))
            {
                throw new InvalidOperationException($"The identity provider returned sign-in error '{errorCode}'.");
            }

            if (!query.TryGetValue("code", out var code))
            {
                throw new InvalidOperationException("The OIDC callback did not include an authorization code.");
            }

            return code;
        }

        private static Dictionary<string, string> ParseQuery(string query) =>
            query.TrimStart('?')
                .Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(segment => segment.Split('=', 2))
                .Where(parts => parts.Length == 2)
                .ToDictionary(
                    parts => Uri.UnescapeDataString(parts[0]),
                    parts => Uri.UnescapeDataString(parts[1]),
                    StringComparer.Ordinal);
    }
}
