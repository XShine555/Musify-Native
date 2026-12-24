using System.Net;
using System.Net.Http.Headers;

using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Services.Caching
{
    sealed class CachingRig : IAsyncDisposable
    {
        public static readonly Uri ApiBase = new Uri("https://musify.test/api/");

        readonly string _directory = Path.Combine(Path.GetTempPath(), $"musify-cache-{Guid.NewGuid():N}");

        readonly BackgroundWork _background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);

        readonly SessionState _session;

        readonly HttpClient _client;

        public CachingRig(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send, bool signedIn)
        {
            Authentication = new TestAuthentication(signedIn ? new AuthenticatedUser("user-1", "One") : null);
            _session = new SessionState(Authentication, NullLogger<SessionState>.Instance);
            var files = new FileResponseStore(
                _directory,
                maximumBytes: 1024 * 1024,
                TimeProvider.System,
                NullLogger<FileResponseStore>.Instance);
            Connectivity = new ApiConnectivity();
            var handler = new ApiCachingHandler(
                new BackgroundResponseStore(files, _background),
                _session,
                Connectivity,
                ApiBase)
            {
                InnerHandler = new DelegatingTestHandler(send)
            };
            _client = new HttpClient(handler);
        }

        public TestAuthentication Authentication { get; }

        public ApiConnectivity Connectivity { get; }

        public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

        public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path)
        {
            var request = new HttpRequestMessage(method, new Uri(ApiBase, path));
            if (Authentication.CurrentUser != null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");

            return _client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        public static HttpResponseMessage Json(string body) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
        };

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            _session.Dispose();
            await _background.DisposeAsync();
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
    }
}
