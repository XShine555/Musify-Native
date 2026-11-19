using System.Net.Http.Headers;
using System.Text.Json;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Auth
{
    /// <summary>Reads the signed-in user's subject and display name from the OIDC userinfo endpoint.</summary>
    sealed class UserInfoClient(HttpClient httpClient)
    {
        public async Task<AuthenticatedUser> GetCurrentUserAsync(
            Uri userInfoEndpoint,
            string accessToken,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, userInfoEndpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                using var errorDocument = await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync(cancellationToken),
                    cancellationToken: cancellationToken);
                var errorCode = OidcJson.ReadString(errorDocument.RootElement, "error");
                throw new OidcTokenEndpointException(response.StatusCode, errorCode);
            }

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var root = document.RootElement;
            var subject = OidcJson.ReadString(root, "sub");

            if (string.IsNullOrWhiteSpace(subject))
            {
                throw new InvalidDataException("The OIDC userinfo response did not include a subject.");
            }

            var name = OidcJson.ReadString(root, "name") ?? OidcJson.ReadString(root, "preferred_username") ?? subject;
            return new AuthenticatedUser(subject, name);
        }
    }
}
