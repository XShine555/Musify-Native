using System.Text.Json;

namespace Musify.Native.Core.Authentication
{
    public sealed class TokenEndpointClient(HttpClient httpClient, NativeAuthOptions options)
    {
        const int DefaultExpiresInSeconds = 300;

        public Task<TokenResponse> RedeemRefreshTokenAsync(
            Uri tokenEndpoint,
            string refreshToken,
            CancellationToken cancellationToken) =>
            RequestAsync(
                tokenEndpoint,
                new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = refreshToken,
                    ["client_id"] = options.ClientId
                },
                cancellationToken);

        public Task<TokenResponse> RedeemAuthorizationCodeAsync(
            Uri tokenEndpoint,
            string code,
            string codeVerifier,
            CancellationToken cancellationToken) =>
            RequestAsync(
                tokenEndpoint,
                new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["redirect_uri"] = options.RedirectUri.AbsoluteUri,
                    ["client_id"] = options.ClientId,
                    ["code_verifier"] = codeVerifier
                },
                cancellationToken);

        async Task<TokenResponse> RequestAsync(
            Uri tokenEndpoint,
            Dictionary<string, string> values,
            CancellationToken cancellationToken)
        {
            using var content = new FormUrlEncodedContent(values);
            using var response = await httpClient.PostAsync(tokenEndpoint, content, cancellationToken);
            using var document = await OidcResponse.ReadJsonAsync(response, cancellationToken);

            var root = document.RootElement;
            var accessToken = root.ReadString("access_token");
            if (string.IsNullOrWhiteSpace(accessToken))
                throw new InvalidDataException("The OIDC token response did not include an access token.");

            return new TokenResponse(accessToken, root.ReadString("refresh_token"), ReadExpiresInSeconds(root));
        }

        static int ReadExpiresInSeconds(JsonElement root) =>
            root.TryGetProperty("expires_in", out var property) && property.TryGetInt32(out var seconds)
                ? seconds
                : DefaultExpiresInSeconds;
    }
}
