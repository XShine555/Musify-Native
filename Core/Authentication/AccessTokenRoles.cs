using System.Buffers.Text;
using System.Text.Json;

namespace Musify.Native.Core.Authentication
{
    // The API authorizes every administration request with the same claim, so this only decides what the app shows.
    // The claim is an object whose keys are role names, for example {"administrator":{"<orgId>":"..."}}.
    public static class AccessTokenRoles
    {
        const string ZitadelRolesClaim = "urn:zitadel:iam:org:project:roles";

        const string AdministratorRole = "administrator";

        const int JwtPartCount = 3;

        public static bool HasAdministratorRole(string accessToken)
        {
            var parts = accessToken.Split('.');
            if (parts.Length != JwtPartCount || parts[1].Length == 0)
                return false;

            byte[] payload;
            try
            {
                payload = Base64Url.DecodeFromChars(parts[1]);
            }
            catch (FormatException)
            {
                return false;
            }

            try
            {
                using var document = JsonDocument.Parse(payload);
                return document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty(ZitadelRolesClaim, out var roles)
                    && roles.ValueKind == JsonValueKind.Object
                    && roles.TryGetProperty(AdministratorRole, out _);
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }
}
