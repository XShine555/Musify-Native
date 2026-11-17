using Native.Core.Auth;
using Native.Core.Services;
using Native.Core.Tests.Scenarios;
using Native.Core.Tests.Support;

namespace Native.Core.Tests.Authentication;

public sealed class SessionStoreFixture : ScenarioFixture
{
    private static readonly Uri Issuer = new("https://idp.test/");
    private const string ClientId = "native-client";

    protected override async Task RunAsync()
    {
        var options = new NativeAuthOptions(Issuer, ClientId, new Uri("http://127.0.0.1:17453/callback"), "openid offline_access");
        var stored = $"{Issuer.AbsoluteUri}\n{ClientId}\nrefresh-1";

        var handler = new FakeIdentityProvider { RefreshToken = "refresh-2" };
        var store = new MemorySessionStore();
        await store.SaveAsync(stored);
        var service = new AuthenticationService(new HttpClient(handler), options, store);
        var changes = 0;
        service.CurrentUserChanged += (_, _) => changes++;
        await service.RestoreSessionAsync();
        Check(service.CurrentUser is { Id: "user-1" } && changes == 1, "Stored session restores the user");
        Check(handler.RefreshTokenSent == "refresh-1", "Restore redeems the stored refresh token");
        Check(await store.LoadAsync() == $"{Issuer.AbsoluteUri}\n{ClientId}\nrefresh-2", "Rotated refresh token is persisted");
        Check(await service.GetAccessTokenAsync() == "access-1", "Restored session provides an access token");
        var requests = handler.RequestCount;
        await service.RestoreSessionAsync();
        Check(handler.RequestCount == requests, "Restore runs once");

        await service.SignOutAsync();
        Check(await store.LoadAsync() is null, "Sign-out clears the stored session");

        handler = new FakeIdentityProvider { TokenError = (System.Net.HttpStatusCode.BadRequest, "invalid_grant"), RefreshToken = "refresh-2" };
        store = new MemorySessionStore();
        await store.SaveAsync(stored);
        service = new AuthenticationService(new HttpClient(handler), options, store);
        await service.RestoreSessionAsync();
        Check(service.CurrentUser is null && await store.LoadAsync() is null, "Rejected refresh token is discarded");

        handler = new FakeIdentityProvider { TokenError = (System.Net.HttpStatusCode.ServiceUnavailable, null), RefreshToken = "refresh-2" };
        store = new MemorySessionStore();
        await store.SaveAsync(stored);
        service = new AuthenticationService(new HttpClient(handler), options, store);
        await service.RestoreSessionAsync();
        Check(service.CurrentUser is null && await store.LoadAsync() == stored, "Transient provider failure keeps the stored token");

        handler = new FakeIdentityProvider { RefreshToken = "refresh-2" };
        store = new MemorySessionStore();
        await store.SaveAsync($"{Issuer.AbsoluteUri}\nother-client\nrefresh-1");
        service = new AuthenticationService(new HttpClient(handler), options, store);
        await service.RestoreSessionAsync();
        Check(service.CurrentUser is null && handler.RequestCount == 0 && await store.LoadAsync() is null,
            "Token saved for another client registration is never redeemed");
    }
}
