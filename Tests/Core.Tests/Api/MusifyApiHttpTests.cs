using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Api
{
    public sealed class MusifyApiHttpTests
    {
        static readonly Uri _baseAddress = new Uri("https://musify.test/api/");

        static readonly Guid _trackId = Guid.Parse("ad2175f7-c6b8-48f0-97ac-a3b78e162176");

        static MusifyApiHttp Create(HttpMessageHandler handler) =>
            Create(handler, NullLogger<MusifyApiHttp>.Instance, TestApi.StorageClient);

        static MusifyApiHttp Create(HttpMessageHandler handler, ILogger<MusifyApiHttp> logger) =>
            Create(handler, logger, TestApi.StorageClient);

        static MusifyApiHttp Create(HttpMessageHandler handler, StorageHttpClient storage) =>
            Create(handler, NullLogger<MusifyApiHttp>.Instance, storage);

        static MusifyApiHttp Create(HttpMessageHandler handler, ILogger<MusifyApiHttp> logger, StorageHttpClient storage) =>
            new MusifyApiHttp(
                new HttpClient(handler),
                storage,
                new MusifyApiOptions { BaseAddress = _baseAddress },
                new TokenProvider(),
                logger);

        static HttpResponseMessage Json(HttpStatusCode status, string body, string mediaType) =>
            new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

        [Fact]
        public async Task ProblemDocumentOfAFailedRequestIsKeptOnTheException()
        {
            var handler = new DelegatingTestHandler((_, _) => Task.FromResult(Json(
                HttpStatusCode.Conflict,
                """{"title":"Name taken","detail":"A playlist with this name exists.","status":409}""",
                "application/problem+json")));
            var http = Create(handler);

            var error = await Assert.ThrowsAsync<MusifyApiException>(
                () => http.GetAsync<bool>("playlists", AuthRequirement.Optional, TestContext.Current.CancellationToken));

            Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
            Assert.NotNull(error.Problem);
            Assert.Equal("Name taken", error.Problem.Title);
            Assert.Equal("A playlist with this name exists.", error.Problem.Detail);
        }

        [Fact]
        public async Task JsonErrorBodyThatIsNotAProblemDocumentIsIgnored()
        {
            var handler = new DelegatingTestHandler((_, _) => Task.FromResult(Json(
                HttpStatusCode.BadGateway,
                "<html>bad gateway</html>",
                "application/json")));
            var http = Create(handler);

            var error = await Assert.ThrowsAsync<MusifyApiException>(
                () => http.GetAsync<bool>("playlists", AuthRequirement.Optional, TestContext.Current.CancellationToken));

            Assert.Equal(HttpStatusCode.BadGateway, error.StatusCode);
            Assert.Null(error.Problem);
        }

        [Fact]
        public async Task ErrorBodyOfAnotherMediaTypeIsNotParsed()
        {
            var handler = new DelegatingTestHandler((_, _) => Task.FromResult(Json(
                HttpStatusCode.Forbidden,
                """{"title":"private upstream diagnostic"}""",
                "text/plain")));
            var http = Create(handler);

            var error = await Assert.ThrowsAsync<MusifyApiException>(
                () => http.GetAsync<bool>("playlists", AuthRequirement.Optional, TestContext.Current.CancellationToken));

            Assert.Null(error.Problem);
            Assert.DoesNotContain("private upstream diagnostic", error.Message);
        }

        [Fact]
        public async Task InjectedClientKeepsItsBaseAddressAndRequestsAreAbsolute()
        {
            Uri? requested = null;
            var handler = new DelegatingTestHandler((request, _) =>
            {
                requested = request.RequestUri;

                return Task.FromResult(Json(HttpStatusCode.OK, "true", "application/json"));
            });
            var client = new HttpClient(handler);
            var http = new MusifyApiHttp(
                client,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = _baseAddress },
                new TokenProvider(),
                NullLogger<MusifyApiHttp>.Instance);

            await http.GetAsync<bool>($"tracks/{_trackId:D}", AuthRequirement.Optional, TestContext.Current.CancellationToken);

            Assert.Null(client.BaseAddress);
            Assert.Equal(new Uri(_baseAddress, $"tracks/{_trackId:D}"), requested);
        }

        [Fact]
        public async Task OptionalAuthenticationSendsNoTokenWhenNobodyIsSignedIn()
        {
            var handler = new RecordingHandler { Response = "true" };
            var http = new MusifyApiHttp(
                new HttpClient(handler),
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = _baseAddress },
                new UnconfiguredAuthentication(),
                NullLogger<MusifyApiHttp>.Instance);

            await http.GetAsync<bool>("config/playback", AuthRequirement.Optional, TestContext.Current.CancellationToken);

            Assert.Equal(1, handler.RequestCount);
            Assert.Null(handler.Authorization);
        }

        [Fact]
        public async Task RequiredAuthenticationFailsBeforeAnyRequestWhenNobodyIsSignedIn()
        {
            var handler = new RecordingHandler { Response = "true" };
            var http = new MusifyApiHttp(
                new HttpClient(handler),
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = _baseAddress },
                new UnconfiguredAuthentication(),
                NullLogger<MusifyApiHttp>.Instance);

            await Assert.ThrowsAsync<SignInRequiredException>(
                () => http.GetAsync<bool>("likes", AuthRequirement.Required, TestContext.Current.CancellationToken));

            Assert.Equal(0, handler.RequestCount);
        }

        [Fact]
        public async Task UnknownAuthenticationRequirementIsRejected()
        {
            var handler = new RecordingHandler { Response = "true" };
            var http = Create(handler);

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => http.GetAsync<bool>("likes", AuthRequirement.Unknown, TestContext.Current.CancellationToken));

            Assert.Equal(0, handler.RequestCount);
        }

        [Fact]
        public async Task CancelledTokenStopsTheRequestBeforeItIsSent()
        {
            var handler = new RecordingHandler { Response = "true" };
            var http = Create(handler);
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => http.GetAsync<bool>("likes", AuthRequirement.Optional, cancellation.Token));

            Assert.Equal(0, handler.RequestCount);
        }

        [Fact]
        public async Task TransportFailureIsLoggedWithItsException()
        {
            var failure = new HttpRequestException("connection refused");
            var logger = new RecordingLogger<MusifyApiHttp>();
            var handler = new DelegatingTestHandler((_, _) => Task.FromException<HttpResponseMessage>(failure));
            var http = Create(handler, logger);

            var thrown = await Assert.ThrowsAsync<HttpRequestException>(
                () => http.GetAsync<bool>("likes", AuthRequirement.Optional, TestContext.Current.CancellationToken));

            Assert.Same(failure, thrown);
            var entry = Assert.Single(logger.Entries, logged => logged.Level == LogLevel.Warning);
            Assert.Same(failure, entry.Exception);
        }

        [Fact]
        public async Task StorageUploadUsesTheInjectedStorageClientAndNeverTheApiClient()
        {
            var apiHandler = new RecordingHandler();
            var storageHandler = new RecordingHandler { Response = string.Empty };
            using var storage = new StorageHttpClient(new HttpClient(storageHandler));
            var http = Create(apiHandler, storage);
            await using var content = new MemoryStream([1, 2, 3]);

            await http.PutStorageObjectAsync(
                "https://storage.test/bucket/object?signature=abc",
                "image/png",
                content,
                TestContext.Current.CancellationToken);

            Assert.Equal(0, apiHandler.RequestCount);
            Assert.Equal(1, storageHandler.RequestCount);
            Assert.Equal(HttpMethod.Put, storageHandler.Method);
            Assert.Null(storageHandler.Authorization);
        }

        [Fact]
        public async Task StorageUploadRejectsAnAddressThatCarriesCredentials()
        {
            var storageHandler = new RecordingHandler();
            using var storage = new StorageHttpClient(new HttpClient(storageHandler));
            var http = Create(new RecordingHandler(), storage);
            await using var content = new MemoryStream([1]);

            await Assert.ThrowsAsync<InvalidDataException>(() => http.PutStorageObjectAsync(
                "https://user:secret@storage.test/object",
                "image/png",
                content,
                TestContext.Current.CancellationToken));

            Assert.Equal(0, storageHandler.RequestCount);
        }

        [Fact]
        public void UnknownCoverSizeIsRejected()
        {
            var http = Create(new RecordingHandler());

            var error = Assert.Throws<ArgumentOutOfRangeException>(
                () => http.GetCoverUri("tracks", _trackId, CoverSize.Unknown));

            Assert.Equal("size", error.ParamName);
        }
    }
}
