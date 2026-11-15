using System.Net;
using System.Text;
using Native.Platforms.Desktop;
using Native.Services;

namespace Native.Tests;

internal static class SessionStoreChecks
{
    private static readonly Uri Issuer = new("https://idp.test/");
    private const string ClientId = "native-client";

    public static async Task RunAsync()
    {
        await CheckDpapiStoreAsync();
        await CheckRestoreAsync();
    }

    private static async Task CheckDpapiStoreAsync()
    {
        if (!OperatingSystem.IsWindows()) return;

        var directory = Path.Combine(Path.GetTempPath(), "musify-session-test-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "session.bin");
        try
        {
            var store = new WindowsDpapiSessionStore(path);
            Assert(await store.LoadAsync() is null, "DPAPI store starts empty");
            Assert(await store.SaveAsync("secret-refresh-token"), "DPAPI store saves");
            Assert(await store.LoadAsync() == "secret-refresh-token", "DPAPI store round-trips");
            Assert(!Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path)).Contains("secret-refresh-token"), "DPAPI blob is not plaintext");

            await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);
            Assert(await store.LoadAsync() is null && !File.Exists(path), "Corrupt DPAPI blob is discarded");

            await store.SaveAsync("again");
            await store.ClearAsync();
            Assert(await store.LoadAsync() is null, "DPAPI store clears");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static async Task CheckRestoreAsync()
    {
        var options = new NativeAuthOptions(Issuer, ClientId, new Uri("http://127.0.0.1:17453/callback"), "openid offline_access");
        var stored = $"{Issuer.AbsoluteUri}\n{ClientId}\nrefresh-1";

        var handler = new FakeIdentityProvider();
        var store = new MemorySessionStore();
        await store.SaveAsync(stored);
        var service = new AuthenticationService(new HttpClient(handler), options, store);
        var changes = 0;
        service.CurrentUserChanged += (_, _) => changes++;
        await service.RestoreSessionAsync();
        Assert(service.CurrentUser is { Id: "user-1" } && changes == 1, "Stored session restores the user");
        Assert(handler.RefreshTokenSent == "refresh-1", "Restore redeems the stored refresh token");
        Assert(await store.LoadAsync() == $"{Issuer.AbsoluteUri}\n{ClientId}\nrefresh-2", "Rotated refresh token is persisted");
        Assert(await service.GetAccessTokenAsync() == "access-1", "Restored session provides an access token");
        var requests = handler.RequestCount;
        await service.RestoreSessionAsync();
        Assert(handler.RequestCount == requests, "Restore runs once");

        await service.SignOutAsync();
        Assert(await store.LoadAsync() is null, "Sign-out clears the stored session");

        handler = new FakeIdentityProvider { TokenError = (HttpStatusCode.BadRequest, "invalid_grant") };
        store = new MemorySessionStore();
        await store.SaveAsync(stored);
        service = new AuthenticationService(new HttpClient(handler), options, store);
        await service.RestoreSessionAsync();
        Assert(service.CurrentUser is null && await store.LoadAsync() is null, "Rejected refresh token is discarded");

        handler = new FakeIdentityProvider { TokenError = (HttpStatusCode.ServiceUnavailable, null) };
        store = new MemorySessionStore();
        await store.SaveAsync(stored);
        service = new AuthenticationService(new HttpClient(handler), options, store);
        await service.RestoreSessionAsync();
        Assert(service.CurrentUser is null && await store.LoadAsync() == stored, "Transient provider failure keeps the stored token");

        handler = new FakeIdentityProvider();
        store = new MemorySessionStore();
        await store.SaveAsync($"{Issuer.AbsoluteUri}\nother-client\nrefresh-1");
        service = new AuthenticationService(new HttpClient(handler), options, store);
        await service.RestoreSessionAsync();
        Assert(service.CurrentUser is null && handler.RequestCount == 0 && await store.LoadAsync() is null,
            "Token saved for another client registration is never redeemed");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("Session store check failed: " + message);
    }

    private sealed class FakeIdentityProvider : HttpMessageHandler
    {
        public (HttpStatusCode Status, string? Error)? TokenError { get; init; }
        public string? RefreshTokenSent { get; private set; }
        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration"))
            {
                return Json("""
                    {"issuer":"https://idp.test/","authorization_endpoint":"https://idp.test/authorize","token_endpoint":"https://idp.test/token","userinfo_endpoint":"https://idp.test/userinfo"}
                    """);
            }

            if (path == "/token")
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                RefreshTokenSent = body.Split('&').Select(part => part.Split('=', 2))
                    .Where(parts => parts[0] == "refresh_token").Select(parts => Uri.UnescapeDataString(parts[1])).FirstOrDefault();
                if (TokenError is { } error)
                {
                    return Json(error.Error is null ? "oops" : $"{{\"error\":\"{error.Error}\"}}", error.Status);
                }

                return Json("""{"access_token":"access-1","refresh_token":"refresh-2","expires_in":300}""");
            }

            if (path == "/userinfo") return Json("""{"sub":"user-1","name":"Test User"}""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json(string value, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(value, Encoding.UTF8, "application/json") };
    }
}
