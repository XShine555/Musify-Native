using System.Net;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;
using Musify.Native.Services.Artwork;

namespace Musify.Native.VisualTests.Controls
{
    static class ArtworkLoadingChecks
    {
        public static async Task RunAsync()
        {
            RunCacheChecks();

            using var image = new WriteableBitmap(
                new PixelSize(16, 16),
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Premul);
            using var stream = new MemoryStream();
            image.Save(stream, PngBitmapEncoderOptions.Default);

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var cancelledRequest = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
            using var handler = new GatedArtworkHandler(stream.ToArray());
            using var client = new HttpClient(handler, disposeHandler: false);
            await using var background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            var downloader = new ArtworkDownloader(client, NullLogger<ArtworkDownloader>.Instance);
            var loader = new ArtworkLoader(downloader, background, NullLogger<ArtworkLoader>.Instance);
            var loaded = Enumerable.Range(0, 5)
                .Select(_ => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously))
                .ToArray();

            for (var index = 0; index < loaded.Length; index++)
            {
                var completion = loaded[index];
                var token = index == loaded.Length - 1 ? cancelledRequest.Token : timeout.Token;
                loader.Load(new ArtworkKey($"https://covers.test/{index}", 64), lease =>
                {
                    using (lease)
                        completion.TrySetResult(Dispatcher.UIThread.CheckAccess() && lease.Bitmap.PixelSize.Width > 0);
                }, token);
            }

            await handler.WaitForInitialRequestsAsync(timeout.Token);
            await cancelledRequest.CancelAsync();
            handler.ReleaseRequests();
            var results = await Task.WhenAll(loaded.Take(4).Select(completion => completion.Task))
                .WaitAsync(timeout.Token);

            var isCachedImageShared = false;
            loader.Load(new ArtworkKey("https://covers.test/0", 64), lease =>
            {
                using (lease)
                    isCachedImageShared = true;
            }, timeout.Token);

            if (!isCachedImageShared)
            {
                throw new InvalidOperationException("A cached artwork image must be handed out without a new request.");
            }

            if (handler.RequestCount != 4 || handler.RequestStartedOnUi || results.Any(loadedOnUi => !loadedOnUi)
                || loaded[4].Task.IsCompleted)
            {
                throw new InvalidOperationException(
                    "Artwork loads must be bounded, skip cancelled requests, and publish decoded images on the UI thread.");
            }
        }

        static void RunCacheChecks()
        {
            var cache = new ArtworkCache(maximumBytes: 2048);
            var first = new ArtworkKey("first", 16);
            var second = new ArtworkKey("second", 16);
            var third = new ArtworkKey("third", 16);
            var firstBitmap = CreateBitmap();
            var secondBitmap = CreateBitmap();
            cache.Add(first, firstBitmap);
            cache.Add(second, secondBitmap);
            var lease = cache.TryAcquire(first);
            cache.Add(third, CreateBitmap());
            cache.Trim();

            if (lease == null || cache.TryAcquire(second) != null || IsDisposed(firstBitmap) || !IsDisposed(secondBitmap))
            {
                throw new InvalidOperationException(
                    "The cache must evict the least recently used unleased image and keep a leased one.");
            }

            lease.Dispose();
            lease.Dispose();
            cache.Add(new ArtworkKey("fourth", 16), CreateBitmap());
            cache.Trim();

            if (cache.TotalBytes > 2048 || cache.Count != 2)
                throw new InvalidOperationException("The cache must stay within its byte budget once leases are returned.");
        }

        static WriteableBitmap CreateBitmap() => new WriteableBitmap(
            new PixelSize(16, 16),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);

        static bool IsDisposed(Bitmap bitmap)
        {
            try
            {
                return bitmap.PixelSize.Width == 0;
            }
            catch (ObjectDisposedException)
            {
                return true;
            }
        }

        sealed class GatedArtworkHandler(byte[] artwork) : HttpMessageHandler
        {
            readonly TaskCompletionSource _initialRequests = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);

            readonly TaskCompletionSource _release = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);

            int _requestCount;

            public int RequestCount => Volatile.Read(ref _requestCount);

            public bool RequestStartedOnUi { get; private set; }

            public Task WaitForInitialRequestsAsync(CancellationToken cancellationToken) =>
                _initialRequests.Task.WaitAsync(cancellationToken);

            public void ReleaseRequests() => _release.SetResult();

            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                if (Dispatcher.UIThread.CheckAccess())
                    RequestStartedOnUi = true;

                if (Interlocked.Increment(ref _requestCount) == 4)
                    _initialRequests.SetResult();

                await _release.Task.WaitAsync(cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(artwork) };
            }
        }
    }
}
