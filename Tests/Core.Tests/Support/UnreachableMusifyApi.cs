using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Authentication;

namespace Musify.Native.Core.Tests.Support
{
    public static class UnreachableMusifyApi
    {
        public static IMusifyApi Create()
        {
            var http = new HttpClient(new DelegatingTestHandler((request, cancellationToken) =>
                Task.FromException<HttpResponseMessage>(new InvalidOperationException(
                    $"The test must not reach the Musify API: {request.Method} {request.RequestUri}."))));

            return new MusifyApiClient(
                http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new UnconfiguredAuthentication(),
                NullLoggerFactory.Instance);
        }
    }
}
