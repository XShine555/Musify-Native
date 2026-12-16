using System.Security.Cryptography;
using System.Text;
using Musify.Native.Core.Authentication;

namespace Musify.Native.Core.Authentication
{
    public sealed class AuthorizationCallback(NativeAuthOptions options)
    {
        public bool IsRedirect(Uri callbackUri) =>
            string.Equals(callbackUri.Scheme, options.RedirectUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(callbackUri.Host, options.RedirectUri.Host, StringComparison.OrdinalIgnoreCase) &&
            callbackUri.Port == options.RedirectUri.Port &&
            string.Equals(
                callbackUri.AbsolutePath.TrimEnd('/'),
                options.RedirectUri.AbsolutePath.TrimEnd('/'),
                StringComparison.Ordinal);

        public string ReadAuthorizationCode(Uri callBackUri, string expectedState)
        {
            var query = ParseQuery(callBackUri.Query);

            if (!query.TryGetValue("state", out var state)
                || !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(state),
                    Encoding.UTF8.GetBytes(expectedState)))
                throw new InvalidOperationException("The OIDC callback state was invalid.");

            if (query.TryGetValue("error", out var errorCode))
                throw new InvalidOperationException($"The identity provider returned sign-in error '{errorCode}'.");

            if (!query.TryGetValue("code", out var code))
                throw new InvalidOperationException("The OIDC callback did not include an authorization code.");

            return code;
        }

        static Dictionary<string, string> ParseQuery(string query) =>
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
