using System.Net;

using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Services.Caching
{
    public sealed class ArtworkCachingHandlerTests : IAsyncLifetime
    {
        readonly string _directory = Path.Combine(Path.GetTempPath(), $"musify-art-{Guid.NewGuid():N}");

        readonly BackgroundWork _background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);

        [Fact]
        public async Task AVersionedCoverIsServedFromDiskWithoutTheNetwork()
        {
            var calls = 0;
            using var client = CreateClient((_, _) =>
            {
                calls++;
                return Task.FromResult(Image([9, 9]));
            });
            var address = new Uri("https://musify.test/api/tracks/1/cover?size=large&v=1");

            await client.GetByteArrayAsync(address, TestContext.Current.CancellationToken);
            var second = await client.GetByteArrayAsync(address, TestContext.Current.CancellationToken);

            Assert.Equal(1, calls);
            Assert.Equal(new byte[] { 9, 9 }, second);
        }

        [Fact]
        public async Task AnUnversionedCoverIsRefetchedAndFallsBackWhenOffline()
        {
            var isOnline = true;
            using var client = CreateClient((_, _) => isOnline
                ? Task.FromResult(Image([1]))
                : throw new HttpRequestException("offline"));
            var address = new Uri("https://musify.test/api/tracks/1/cover?size=small");

            await client.GetByteArrayAsync(address, TestContext.Current.CancellationToken);
            isOnline = false;
            var offline = await client.GetByteArrayAsync(address, TestContext.Current.CancellationToken);

            Assert.Equal(new byte[] { 1 }, offline);
        }

        [Fact]
        public async Task ANonImageResponseIsNotCached()
        {
            var isOnline = true;
            using var client = CreateClient((_, _) => isOnline
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("text", System.Text.Encoding.UTF8, "text/plain")
                })
                : throw new HttpRequestException("offline"));
            var address = new Uri("https://musify.test/api/tracks/1/cover?size=small");

            await client.GetByteArrayAsync(address, TestContext.Current.CancellationToken);
            isOnline = false;

            await Assert.ThrowsAsync<HttpRequestException>(
                () => client.GetByteArrayAsync(address, TestContext.Current.CancellationToken));
        }

        public ValueTask InitializeAsync() => ValueTask.CompletedTask;

        public async ValueTask DisposeAsync()
        {
            await _background.DisposeAsync();
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        static HttpResponseMessage Image(byte[] body)
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/webp");

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }

        HttpClient CreateClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        {
            var store = new FileResponseStore(
                _directory,
                maximumBytes: 1024 * 1024,
                TimeProvider.System,
                NullLogger<FileResponseStore>.Instance);

            return new HttpClient(new ArtworkCachingHandler(new BackgroundResponseStore(store, _background)) { InnerHandler = new DelegatingTestHandler(send) });
        }
    }
}
