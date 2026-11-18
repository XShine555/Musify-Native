using System.Text.Json;

namespace Native.Core.Auth
{
    /// <summary>Posts to the OIDC token endpoint for authorization-code and refresh-token grants.</summary>
    internal sealed class TokenEndpointClient(HttpClient httpClient)
    {
        private const int DefaultExpiresInSeconds = 300;

        public async Task<TokenResponse> RequestAsync(
            Uri tokenEndpoint,
            Dictionary<string, string> values,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, tokenEndpoint)
            {
                Content = new FormUrlEncodedContent(values)
            };
            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                string? errorCode = null;
                try
                {
                    using var errorDocument = await JsonDocument.ParseAsync(
                        await response.Content.ReadAsStreamAsync(cancellationToken),
                        cancellationToken: cancellationToken);
                    errorCode = OidcJson.ReadString(errorDocument.RootElement, "error");
                }
                catch (JsonException)
                {
                    // The error body is optional; the status code still reaches the caller.
                }

                throw new OidcTokenEndpointException(response.StatusCode, errorCode);
            }

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var root = document.RootElement;
            var accessToken = OidcJson.ReadString(root, "access_token");
            var expiresIn = root.TryGetProperty("expires_in", out var expiresProperty)
                && expiresProperty.TryGetInt32(out var expires)
                    ? expires
                    : DefaultExpiresInSeconds;

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                throw new InvalidDataException("The OIDC token response did not include an access token.");
            }

            return new TokenResponse(accessToken, OidcJson.ReadString(root, "refresh_token"), expiresIn);
        }
    }
}
