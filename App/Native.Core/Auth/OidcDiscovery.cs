using System.Text.Json;
using Native.Core.Services.Authentication;

namespace Native.Core.Auth
{
    /// <summary>Loads and validates the OIDC discovery document for the configured issuer.</summary>
    internal static class OidcDiscovery
    {
        public static async Task<OidcMetadata> LoadAsync(
            HttpClient httpClient,
            NativeAuthOptions options,
            CancellationToken cancellationToken)
        {
            var metadataUri = new Uri(options.Issuer, ".well-known/openid-configuration");

            using var response = await httpClient.GetAsync(metadataUri, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var root = document.RootElement;

            var issuer = OidcJson.ReadString(root, "issuer");
            var authorizationEndpoint = ReadEndpoint(
                root,
                "authorization_endpoint",
                options.Issuer,
                options.AllowInsecureHttp);
            var tokenEndpoint = ReadEndpoint(root, "token_endpoint", options.Issuer, options.AllowInsecureHttp);
            var userInfoEndpoint = ReadEndpoint(root, "userinfo_endpoint", options.Issuer, options.AllowInsecureHttp);

            if (!string.Equals(issuer?.TrimEnd('/'), options.Issuer.AbsoluteUri.TrimEnd('/'), StringComparison.Ordinal))
            {
                throw new InvalidDataException("The OIDC discovery issuer did not match the configured issuer.");
            }

            return new OidcMetadata(authorizationEndpoint, tokenEndpoint, userInfoEndpoint);
        }

        internal static Uri ReadEndpoint(JsonElement root, string propertyName, Uri issuer, bool allowInsecureHttp)
        {
            var value = OidcJson.ReadString(root, propertyName);

            if (!Uri.TryCreate(value, UriKind.Absolute, out var endpoint) ||
                (endpoint.Scheme != Uri.UriSchemeHttps &&
                    !(endpoint.Scheme == Uri.UriSchemeHttp &&
                        (allowInsecureHttp
                            ? IsSameAuthority(endpoint, issuer) && issuer.Scheme == Uri.UriSchemeHttp
                            : endpoint.IsLoopback))) ||
                !string.IsNullOrEmpty(endpoint.UserInfo))
            {
                throw new InvalidDataException($"OIDC discovery returned an invalid {propertyName}.");
            }

            return endpoint;
        }

        private static bool IsSameAuthority(Uri endpoint, Uri issuer) =>
            string.Equals(endpoint.Authority, issuer.Authority, StringComparison.OrdinalIgnoreCase);
    }
}
