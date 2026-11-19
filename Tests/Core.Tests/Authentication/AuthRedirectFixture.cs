using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Auth;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Session;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.Authentication.OAuthTextParser;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class AuthRedirectFixture : ScenarioFixture
    {
        static readonly NativeAuthOptions _options = new NativeAuthOptions(
            new Uri("https://idp.test/"),
            "native-client",
            new Uri("http://127.0.0.1:17453/callback"),
            "openid profile email offline_access", AllowInsecureHttp: false);

        protected override async Task RunAsync()
        {
            await CheckValidCallbackAndPkceAsync();
            await CheckInvalidCallbacksAsync();
            await CheckCancellationAsync();
        }

        async Task CheckValidCallbackAndPkceAsync()
        {
            var handler = new FakeIdentityProvider();
            using var httpClient = new HttpClient(handler);
            var store = new MemorySessionStore();
            var redirectFlow = new FakeRedirectFlow((authorizationUri, redirectUri, _) =>
            {
                var query = ParseQuery(authorizationUri.Query);
                var callback = new UriBuilder(redirectUri)
                {
                    Query = $"code=authorization-code&state={Uri.EscapeDataString(query["state"])}"
                };

                return Task.FromResult(callback.Uri);
            });

            var service = new AuthenticationService(httpClient, _options, store, redirectFlow, TestClock.Create(), NullLogger<AuthenticationService>.Instance);
            var changeCount = 0;
            service.CurrentUserChanged += (_, _) => changeCount++;

            await service.SignInAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(service.CurrentUser?.Id == "user-1" && changeCount == 1, "Valid redirect completes sign-in");
            Check(redirectFlow.Timeout == TimeSpan.FromMinutes(5),
                "Redirect flow receives the existing five-minute timeout");
            Check(handler.TokenRequest != null, "Authorization code reaches the token endpoint");

            var tokenRequest = ParseForm(handler.TokenRequest ?? string.Empty);
            Check(tokenRequest.GetValueOrDefault("grant_type") == "authorization_code" &&
                  tokenRequest.GetValueOrDefault("code") == "authorization-code",
                "Callback code is exchanged as an authorization-code grant");
            Check(tokenRequest.GetValueOrDefault("redirect_uri") == _options.RedirectUri.AbsoluteUri,
                "Token exchange keeps the registered redirect URI");

            var challengeQuery = ParseQuery(redirectFlow.AuthorizationUri!.Query);
            var verifier = tokenRequest.GetValueOrDefault("code_verifier") ?? string.Empty;
            Check(challengeQuery.GetValueOrDefault("code_challenge_method") == "S256" &&
                  challengeQuery.GetValueOrDefault("code_challenge") == S256Challenge(verifier),
                "Authorization request and code exchange preserve PKCE S256");
            Check(
                await store.LoadAsync(cancellationToken: TestContext.Current.CancellationToken)
                    == $"{_options.Issuer.AbsoluteUri}\n{_options.ClientId}\nrefresh-1",
                "Successful sign-in persists the refresh token");
        }

        async Task CheckInvalidCallbacksAsync()
        {
            var wrongStateFlow = new FakeRedirectFlow((authorizationUri, redirectUri, _) =>
            {
                var state = ParseQuery(authorizationUri.Query)["state"] + "-wrong";
                return Task.FromResult(new UriBuilder(redirectUri)
                {
                    Query = $"code=authorization-code&state={Uri.EscapeDataString(state)}"
                }.Uri);
            });

            Check(await IsRejectedBeforeTokenExchangeAsync(wrongStateFlow),
                "Callback with mismatched state is rejected before token exchange");

            var wrongRedirectFlow = new FakeRedirectFlow((authorizationUri, _, _) =>
            {
                var state = ParseQuery(authorizationUri.Query)["state"];
                return Task.FromResult(new UriBuilder("https://attacker.test/callback")
                {
                    Query = $"code=authorization-code&state={Uri.EscapeDataString(state)}"
                }.Uri);
            });

            Check(await IsRejectedBeforeTokenExchangeAsync(wrongRedirectFlow),
                "Callback with mismatched redirect is rejected before token exchange");
        }

        static async Task<bool> IsRejectedBeforeTokenExchangeAsync(FakeRedirectFlow redirectFlow)
        {
            var handler = new FakeIdentityProvider();
            using var httpClient = new HttpClient(handler);
            var service = new AuthenticationService(httpClient, _options, redirectFlow: redirectFlow, sessionStore: null, timeProvider: TestClock.Create(), logger: NullLogger<AuthenticationService>.Instance);
            try
            {
                await service.SignInAsync(cancellationToken: TestContext.Current.CancellationToken);
            }
            catch (InvalidOperationException)
            {
                return handler.TokenRequest == null;
            }

            return false;
        }

        async Task CheckCancellationAsync()
        {
            var redirectFlow = new FakeRedirectFlow(async (_, _, cancellationToken) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return _options.RedirectUri;
            });

            var handler = new FakeIdentityProvider();
            using var httpClient = new HttpClient(handler);
            var service = new AuthenticationService(httpClient, _options, redirectFlow: redirectFlow, sessionStore: null, timeProvider: TestClock.Create(), logger: NullLogger<AuthenticationService>.Instance);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(25));
            var canceledWithoutExchange = false;
            try
            {
                await service.SignInAsync(cancellation.Token);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                canceledWithoutExchange = handler.TokenRequest == null;
            }

            Check(canceledWithoutExchange, "Cancellation during redirect does not exchange a token");
        }
    }
}
