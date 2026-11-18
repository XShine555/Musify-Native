using System.Runtime.CompilerServices;
using Native.Core.Api;
using Native.Core.Models.Users;
using Native.Core.Services.Session;

namespace Native.Core.Tests.Support
{
    public static class TestApi
    {
        // MusifyApiClient sets BaseAddress on the HttpClient it receives, so one client is shared per HttpClient.
        private static readonly ConditionalWeakTable<HttpClient, MusifyApiClient> ApiClients = new();

        public static TestAuthentication CreateAuthentication(string accountId) =>
            new(new AuthenticatedUser(accountId, accountId));

        public static MusifyApiClient CreateApi(HttpClient http, IAccessTokenProvider authentication) =>
            ApiClients.GetValue(http, client => new MusifyApiClient(client,
                new MusifyApiOptions(new Uri("https://musify.test/api/")), authentication));
    }
}
