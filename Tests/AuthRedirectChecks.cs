using System.Net;
using System.Security.Cryptography;
using System.Text;
using Native.Core.Services;
using Native.Core.Auth;

namespace Native.Tests;

internal static class AuthRedirectChecks
{
    private static readonly NativeAuthOptions Options = new(
        new Uri("https://idp.test/"),
        "native-client",
        new Uri("http://127.0.0.1:17453/callback"),
        "openid profile email offline_access");

    public static async Task RunAsync()
    {
        await CheckValidCallbackAndPkceAsync();
        await CheckInvalidCallbacksAsync();
        await CheckCancellationAsync();
    }

    private static async Task CheckValidCallbackAndPkceAsync()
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
        var service = new AuthenticationService(httpClient, Options, store, redirectFlow);
        var changeCount = 0;
        service.CurrentUserChanged += (_, _) => changeCount++;

        await service.SignInAsync();

        Assert(service.CurrentUser is { Id: "user-1" } && changeCount == 1, "Valid redirect completes sign-in");
        Assert(redirectFlow.Timeout == TimeSpan.FromMinutes(5), "Redirect flow receives the existing five-minute timeout");
        Assert(handler.TokenRequest is not null, "Authorization code reaches the token endpoint");
        var tokenRequest = ParseForm(handler.TokenRequest!);
        Assert(tokenRequest["grant_type"] == "authorization_code" && tokenRequest["code"] == "authorization-code",
            "Callback code is exchanged as an authorization-code grant");
        Assert(tokenRequest["redirect_uri"] == Options.RedirectUri.AbsoluteUri, "Token exchange keeps the registered redirect URI");

        var challengeQuery = ParseQuery(redirectFlow.AuthorizationUri!.Query);
        var verifier = tokenRequest["code_verifier"];
        var expectedChallenge = Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        Assert(challengeQuery["code_challenge_method"] == "S256" && challengeQuery["code_challenge"] == expectedChallenge,
            "Authorization request and code exchange preserve PKCE S256");
        Assert(await store.LoadAsync() == $"{Options.Issuer.AbsoluteUri}\n{Options.ClientId}\nrefresh-1",
            "Successful sign-in persists the refresh token");
    }

    private static async Task CheckInvalidCallbacksAsync()
    {
        var wrongStateFlow = new FakeRedirectFlow((authorizationUri, redirectUri, _) =>
        {
            var state = ParseQuery(authorizationUri.Query)["state"] + "-wrong";
            return Task.FromResult(new UriBuilder(redirectUri) { Query = $"code=authorization-code&state={Uri.EscapeDataString(state)}" }.Uri);
        });
        await AssertCallbackRejectedAsync(wrongStateFlow, "Callback with mismatched state is rejected before token exchange");

        var wrongRedirectFlow = new FakeRedirectFlow((authorizationUri, _, _) =>
        {
            var state = ParseQuery(authorizationUri.Query)["state"];
            return Task.FromResult(new UriBuilder("https://attacker.test/callback")
            {
                Query = $"code=authorization-code&state={Uri.EscapeDataString(state)}"
            }.Uri);
        });
        await AssertCallbackRejectedAsync(wrongRedirectFlow, "Callback with mismatched redirect is rejected before token exchange");
    }

    private static async Task AssertCallbackRejectedAsync(FakeRedirectFlow redirectFlow, string message)
    {
        var handler = new FakeIdentityProvider();
        using var httpClient = new HttpClient(handler);
        var service = new AuthenticationService(httpClient, Options, redirectFlow: redirectFlow);
        try
        {
            await service.SignInAsync();
        }
        catch (InvalidOperationException)
        {
            Assert(handler.TokenRequest is null, message);
            return;
        }

        throw new Exception("Failed: " + message);
    }

    private static async Task CheckCancellationAsync()
    {
        var redirectFlow = new FakeRedirectFlow(async (_, _, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Options.RedirectUri;
        });
        var handler = new FakeIdentityProvider();
        using var httpClient = new HttpClient(handler);
        var service = new AuthenticationService(httpClient, Options, redirectFlow: redirectFlow);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(25));
        try
        {
            await service.SignInAsync(cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Assert(handler.TokenRequest is null, "Cancellation during redirect does not exchange a token");
            return;
        }

        throw new Exception("Failed: redirect cancellation is observed.");
    }

    private static Dictionary<string, string> ParseQuery(string query) => ParsePairs(query.TrimStart('?'));

    private static Dictionary<string, string> ParseForm(string form) => ParsePairs(form.Replace('+', ' '));

    private static Dictionary<string, string> ParsePairs(string text) => text.Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(pair => pair.Split('=', 2))
        .ToDictionary(parts => Uri.UnescapeDataString(parts[0]), parts => Uri.UnescapeDataString(parts[1]), StringComparer.Ordinal);

    private static string Base64UrlEncode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }

    private sealed class FakeRedirectFlow(Func<Uri, Uri, CancellationToken, Task<Uri>> getCallback) : IAuthenticationRedirectFlow
    {
        public Uri? AuthorizationUri { get; private set; }
        public TimeSpan Timeout { get; private set; }

        public Task<Uri> WaitForCallbackAsync(Uri authorizationUri, Uri redirectUri, TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            AuthorizationUri = authorizationUri;
            Timeout = timeout;
            return getCallback(authorizationUri, redirectUri, cancellationToken);
        }
    }

    private sealed class FakeIdentityProvider : HttpMessageHandler
    {
        public string? TokenRequest { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/.well-known/openid-configuration")
            {
                return Json("""
                    {"issuer":"https://idp.test/","authorization_endpoint":"https://idp.test/authorize","token_endpoint":"https://idp.test/token","userinfo_endpoint":"https://idp.test/userinfo"}
                    """);
            }

            if (path == "/token")
            {
                TokenRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
                return Json("""{"access_token":"access-1","refresh_token":"refresh-1","expires_in":300}""");
            }

            if (path == "/userinfo") return Json("""{"sub":"user-1","name":"Test User"}""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json(string value) =>
            new(HttpStatusCode.OK) { Content = new StringContent(value, Encoding.UTF8, "application/json") };
    }
}
