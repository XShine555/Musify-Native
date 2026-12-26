using System.Net;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Authentication
{
    sealed class FakeIdentityProvider : HttpMessageHandler
    {
        const string DiscoveryJson =
            """{"issuer":"https://idp.test/","authorization_endpoint":"https://idp.test/authorize","token_endpoint":"https://idp.test/token","userinfo_endpoint":"https://idp.test/userinfo"}""";

        public (HttpStatusCode Status, string? Error)? TokenError { get; set; }

        public string RefreshToken { get; set; } = "refresh-1";

        public Task? TokenGate { get; set; }

        public int TokenRequestCount { get; private set; }

        public string? TokenRequest { get; private set; }

        public string? RefreshTokenSent { get; private set; }

        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
                return TestResponses.JsonText(DiscoveryJson, statusCode: HttpStatusCode.OK);

            if (path == "/token")
            {
                TokenRequestCount++;
                TokenRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
                RefreshTokenSent = OAuthTextParser.ParseForm(TokenRequest).GetValueOrDefault("refresh_token");

                if (TokenGate != null)
                    await TokenGate.WaitAsync(cancellationToken);

                var error = TokenError;
                if (error != null)
                    return TestResponses.JsonText(
                        error.Value.Error == null ? "oops" : $"{{\"error\":\"{error.Value.Error}\"}}",
                        error.Value.Status);

                return TestResponses.JsonText(
                    $"{{\"access_token\":\"access-{TokenRequestCount}\",\"refresh_token\":\"{RefreshToken}\",\"expires_in\":300}}",
                    statusCode: HttpStatusCode.OK);
            }

            if (path == "/userinfo")
                return TestResponses.JsonText("{\"sub\":\"user-1\",\"name\":\"Test User\"}", statusCode: HttpStatusCode.OK);

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }
}
