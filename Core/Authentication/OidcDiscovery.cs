using System.Text.Json;
using Musify.Native.Core.Authentication;

namespace Musify.Native.Core.Authentication
{
    public sealed class OidcDiscovery(HttpClient httpClient, NativeAuthOptions options)
    {
        public async Task<OidcMetadata> LoadAsync(CancellationToken cancellationToken)
        {
            var metadataUri = new Uri(options.Issuer, ".well-known/openid-configuration");

            using var response = await httpClient.GetAsync(metadataUri, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var root = document.RootElement;

            var issuer = root.ReadString("issuer");
            var authorizationEndpoint = ReadEndpoint(root, "authorization_endpoint");
            var tokenEndpoint = ReadEndpoint(root, "token_endpoint");
            var userInfoEndpoint = ReadEndpoint(root, "userinfo_endpoint");

            if (!string.Equals(issuer?.TrimEnd('/'), options.Issuer.AbsoluteUri.TrimEnd('/'), StringComparison.Ordinal))
                throw new InvalidDataException("The OIDC discovery issuer did not match the configured issuer.");

            return new OidcMetadata(authorizationEndpoint, tokenEndpoint, userInfoEndpoint);
        }

        internal Uri ReadEndpoint(JsonElement root, string propertyName)
        {
            var value = root.ReadString(propertyName);

            if (!Uri.TryCreate(value, UriKind.Absolute, out var endpoint) || !string.IsNullOrEmpty(endpoint.UserInfo))
                throw new InvalidDataException($"OIDC discovery returned an invalid {propertyName}.");

            bool isHttps = endpoint.Scheme == Uri.UriSchemeHttps;
            bool isHttp = endpoint.Scheme == Uri.UriSchemeHttp;
            bool isAllowedHttp = isHttp &&
                (options.AllowInsecureHttp
                    ? IsSameAuthority(endpoint, options.Issuer) && options.Issuer.Scheme == Uri.UriSchemeHttp
                    : endpoint.IsLoopback);

            if (!isHttps && !isAllowedHttp)
                throw new InvalidDataException($"OIDC discovery returned an invalid {propertyName}.");

            return endpoint;
        }

        static bool IsSameAuthority(Uri endpoint, Uri issuer) =>
            string.Equals(endpoint.Authority, issuer.Authority, StringComparison.OrdinalIgnoreCase);
    }
}
