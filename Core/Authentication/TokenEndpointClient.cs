using System.Text.Json;

namespace Musify.Native.Core.Authentication
{
    public sealed class TokenEndpointClient(HttpClient httpClient)
    {
        const int DefaultExpiresInSeconds = 300;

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
                    errorCode = errorDocument.RootElement.ReadString("error");
                }
                catch (JsonException)
                {
                    // A non-JSON error body leaves errorCode null; the status code still describes the failure.
                }

                throw new OidcTokenEndpointException(response.StatusCode, errorCode);
            }

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var root = document.RootElement;
            var accessToken = root.ReadString("access_token");
            var expiresIn = root.TryGetProperty("expires_in", out var expiresProperty)
                && expiresProperty.TryGetInt32(out var expires)
                    ? expires
                    : DefaultExpiresInSeconds;

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                throw new InvalidDataException("The OIDC token response did not include an access token.");
            }

            return new TokenResponse(accessToken, root.ReadString("refresh_token"), expiresIn);
        }
    }
}
