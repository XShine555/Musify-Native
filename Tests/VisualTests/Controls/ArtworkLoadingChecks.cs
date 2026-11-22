using System.Net;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;
using Musify.Native.Services;

namespace Musify.Native.VisualTests.Controls
{
    static class ArtworkLoadingChecks
    {
        public static async Task RunAsync()
        {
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
                loader.Load($"https://covers.test/{index}", bitmap =>
                {
                    using (bitmap)
                        completion.TrySetResult(Dispatcher.UIThread.CheckAccess() && bitmap.PixelSize.Width > 0);
                }, token);
            }

            await handler.WaitForInitialRequestsAsync(timeout.Token);
            await cancelledRequest.CancelAsync();
            handler.ReleaseRequests();
            var results = await Task.WhenAll(loaded.Take(4).Select(completion => completion.Task))
                .WaitAsync(timeout.Token);

            if (handler.RequestCount != 4 || handler.RequestStartedOnUi || results.Any(loadedOnUi => !loadedOnUi)
                || loaded[4].Task.IsCompleted)
            {
                throw new InvalidOperationException(
                    "Artwork loads must be bounded, skip cancelled requests, and publish decoded images on the UI thread.");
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
