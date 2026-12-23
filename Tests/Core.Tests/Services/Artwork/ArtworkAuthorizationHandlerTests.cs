using System.Net;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Tests.Services.Artwork
{
    public sealed class ArtworkAuthorizationHandlerTests
    {
        [Theory]
        [InlineData("https://musify.test/api/playlists/1/cover", "Bearer token")]
        [InlineData("https://images.test/api/playlists/1/cover", null)]
        [InlineData("https://musify.test/other/cover", null)]
        public async Task SendsTheTokenOnlyToTheMusifyApi(string address, string? expectedAuthorization)
        {
            var recorder = new RecordingHandler();
            var options = new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") };
            using var client = new HttpClient(
                new ArtworkAuthorizationHandler(new FixedTokenProvider(), options) { InnerHandler = recorder });

            using var response = await client.GetAsync(address, TestContext.Current.CancellationToken);

            Assert.Equal(expectedAuthorization, recorder.Authorization);
        }

        sealed class FixedTokenProvider : IAccessTokenProvider
        {
            public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
                ValueTask.FromResult<string?>("token");
        }

        sealed class RecordingHandler : HttpMessageHandler
        {
            public string? Authorization { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                Authorization = request.Headers.Authorization?.ToString();

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            }
        }
    }
}
