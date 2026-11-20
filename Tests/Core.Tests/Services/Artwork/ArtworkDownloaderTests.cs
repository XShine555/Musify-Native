using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Services.Artwork
{
    public sealed class ArtworkDownloaderTests
    {
        static readonly byte[] _image = [1, 2, 3, 4];

        [Fact]
        public async Task DownloadsTheImageBytes()
        {
            var downloader = CreateDownloader((_, _) => RespondAsync(HttpStatusCode.OK, _image));

            var bytes = await downloader.DownloadAsync("https://cdn.test/cover.jpg", TestContext.Current.CancellationToken);

            Assert.Equal(_image, bytes);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("/relative/cover.jpg")]
        [InlineData("ftp://cdn.test/cover.jpg")]
        [InlineData("https://user:secret@cdn.test/cover.jpg")]
        public async Task UnusableAddressReturnsNullWithoutRequest(string? address)
        {
            var requestCount = 0;
            var downloader = CreateDownloader((_, _) =>
            {
                requestCount++;
                return RespondAsync(HttpStatusCode.OK, _image);
            });

            var bytes = await downloader.DownloadAsync(address, TestContext.Current.CancellationToken);

            Assert.Null(bytes);
            Assert.Equal(0, requestCount);
        }

        [Fact]
        public async Task UnsuccessfulResponseReturnsNull()
        {
            var downloader = CreateDownloader((_, _) => RespondAsync(HttpStatusCode.NotFound, []));

            var bytes = await downloader.DownloadAsync("https://cdn.test/cover.jpg", TestContext.Current.CancellationToken);

            Assert.Null(bytes);
        }

        [Fact]
        public async Task NetworkFailureReturnsNull()
        {
            var downloader = CreateDownloader((_, _) => throw new HttpRequestException("unreachable"));

            var bytes = await downloader.DownloadAsync("https://cdn.test/cover.jpg", TestContext.Current.CancellationToken);

            Assert.Null(bytes);
        }

        [Fact]
        public async Task ImageLargerThanTheLimitReturnsNull()
        {
            var oversized = new byte[ArtworkDownloader.MaximumArtworkBytes + 1];
            var downloader = CreateDownloader((_, _) => RespondAsync(HttpStatusCode.OK, oversized));

            var bytes = await downloader.DownloadAsync("https://cdn.test/cover.jpg", TestContext.Current.CancellationToken);

            Assert.Null(bytes);
        }

        [Fact]
        public async Task CancellationByTheCallerPropagates()
        {
            using var cancellation = new CancellationTokenSource();
            var downloader = CreateDownloader(async (_, token) =>
            {
                await cancellation.CancelAsync();
                token.ThrowIfCancellationRequested();
                return new HttpResponseMessage(HttpStatusCode.OK);
            });

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => downloader.DownloadAsync("https://cdn.test/cover.jpg", cancellation.Token));
        }

        static ArtworkDownloader CreateDownloader(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
            new ArtworkDownloader(new HttpClient(new DelegatingTestHandler(send)), NullLogger<ArtworkDownloader>.Instance);

        static Task<HttpResponseMessage> RespondAsync(HttpStatusCode status, byte[] content) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(content) });
    }
}
