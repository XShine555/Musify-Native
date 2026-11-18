using System.Text.Json;

namespace Native.Core.Tests.Authentication
{
    internal static class OidcEndpointJson
    {
        public static JsonDocument Create(string authorizationEndpoint)
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                writer.WriteString("authorization_endpoint", authorizationEndpoint);
                writer.WriteEndObject();
            }

            return JsonDocument.Parse(stream.ToArray());
        }
    }
}
