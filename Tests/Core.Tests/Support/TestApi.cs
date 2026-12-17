using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Tests.Support
{
    public static class TestApi
    {
        public static readonly StorageHttpClient StorageClient = new StorageHttpClient(new HttpClient());

        static readonly ConditionalWeakTable<HttpClient, MusifyApiClient> _apiClients = new ConditionalWeakTable<HttpClient, MusifyApiClient>();

        public static TestAuthentication CreateAuthentication(string accountId) =>
            new TestAuthentication(new AuthenticatedUser(accountId, accountId));

        public static MusifyApiClient CreateApi(HttpClient http, IAccessTokenProvider authentication) =>
            _apiClients.GetValue(http, client => new MusifyApiClient(
                client,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                authentication,
                NullLoggerFactory.Instance));
    }
}
