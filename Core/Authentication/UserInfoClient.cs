using System.Net.Http.Headers;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Authentication
{
    public sealed class UserInfoClient(HttpClient httpClient)
    {
        public async Task<AuthenticatedUser> GetCurrentUserAsync(
            Uri userInfoEndpoint,
            string accessToken,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, userInfoEndpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            using var document = await OidcResponse.ReadJsonAsync(response, cancellationToken);

            var root = document.RootElement;
            var subject = root.ReadString("sub");
            if (string.IsNullOrWhiteSpace(subject))
                throw new InvalidDataException("The OIDC userinfo response did not include a subject.");

            var name = root.ReadString("name") ?? root.ReadString("preferred_username") ?? subject;

            return new AuthenticatedUser(subject, name)
            {
                IsAdministrator = AccessTokenRoles.HasAdministratorRole(accessToken)
            };
        }
    }
}
