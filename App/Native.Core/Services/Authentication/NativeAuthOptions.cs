using Native.Core.Services.Configuration;

namespace Native.Core.Services.Authentication
{
    public sealed record NativeAuthOptions(
        Uri Issuer,
        string ClientId,
        Uri RedirectUri,
        string Scope,
        bool AllowInsecureHttp)
    {
        public static NativeAuthOptions? FromEnvironment()
        {
            var issuerText = NativeConfiguration.GetValue("MUSIFY_OIDC_ISSUER", "oidcIssuer");
            var clientId = NativeConfiguration.GetValue("MUSIFY_OIDC_CLIENT_ID", "oidcClientId");
            var redirectText = NativeConfiguration.GetValue("MUSIFY_OIDC_REDIRECT_URI", "oidcRedirectUri");
            var allowInsecureHttpText = NativeConfiguration.GetValue(
                "MUSIFY_OIDC_ALLOW_INSECURE_HTTP",
                "oidcAllowInsecureHttp");

            var allowInsecureHttp = false;
            if (!string.IsNullOrWhiteSpace(allowInsecureHttpText)
                && !bool.TryParse(allowInsecureHttpText, out allowInsecureHttp))
            {
                throw new InvalidOperationException("MUSIFY_OIDC_ALLOW_INSECURE_HTTP must be 'true' or 'false'.");
            }

            if (string.IsNullOrWhiteSpace(issuerText)
                && string.IsNullOrWhiteSpace(clientId)
                && string.IsNullOrWhiteSpace(redirectText))
            {
                return null;
            }

            if (!Uri.TryCreate(issuerText, UriKind.Absolute, out var issuer)
                || !Uri.TryCreate(redirectText, UriKind.Absolute, out var redirectUri)
                || string.IsNullOrWhiteSpace(clientId)
                || (issuer.Scheme != Uri.UriSchemeHttps
                    && !IsLoopbackHttp(issuer)
                    && !(allowInsecureHttp && issuer.Scheme == Uri.UriSchemeHttp))
                || (redirectUri.Scheme != Uri.UriSchemeHttps
                    && !IsLoopbackHttp(redirectUri)
                    && !IsCustomScheme(redirectUri))
                || !string.IsNullOrEmpty(issuer.UserInfo)
                || !string.IsNullOrEmpty(redirectUri.UserInfo))
            {
                throw new InvalidOperationException(
                    "Set MUSIFY_OIDC_ISSUER, MUSIFY_OIDC_CLIENT_ID, and MUSIFY_OIDC_REDIRECT_URI to valid public OIDC client settings.");
            }

            var scope = NativeConfiguration.GetValue("MUSIFY_OIDC_SCOPE", "oidcScope");

            return new NativeAuthOptions(
                new Uri(issuer.AbsoluteUri.TrimEnd('/') + "/"),
                clientId,
                redirectUri,
                string.IsNullOrWhiteSpace(scope) ? "openid profile email offline_access" : scope.Trim(),
                allowInsecureHttp);
        }

        private static bool IsLoopbackHttp(Uri uri) => uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;

        private static bool IsCustomScheme(Uri uri) => uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps;
    }
}
