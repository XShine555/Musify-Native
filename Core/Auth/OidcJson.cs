using System.Text.Json;

namespace Musify.Native.Core.Auth
{
    static class OidcJson
    {
        public static string? ReadString(JsonElement root, string propertyName) =>
            root.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
                ? property.GetString()
                : null;
    }
}
