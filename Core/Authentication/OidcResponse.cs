using System.Text.Json;

namespace Musify.Native.Core.Authentication
{
    static class OidcResponse
    {
        public static async Task<JsonDocument> ReadJsonAsync(
            HttpResponseMessage response,
            CancellationToken cancellationToken)
        {
            if (!response.IsSuccessStatusCode)
                throw new OidcTokenEndpointException(
                    response.StatusCode,
                    await ReadErrorCodeAsync(response, cancellationToken));

            return await ParseAsync(response, cancellationToken);
        }

        static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            try
            {
                using var document = await ParseAsync(response, cancellationToken);
                var root = document.RootElement;

                return root.ValueKind == JsonValueKind.Object ? root.ReadString("error") : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        static async Task<JsonDocument> ParseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);

            return await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken);
        }
    }
}
