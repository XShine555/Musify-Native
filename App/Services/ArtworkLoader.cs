using Avalonia.Media.Imaging;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.Services
{
    public sealed class ArtworkLoader(
        ArtworkDownloader downloader,
        BackgroundWork background,
        ILogger<ArtworkLoader> logger)
    {
        const int DecodeWidthPixels = 512;

        // The receiver owns and disposes the bitmap. Unexpected failures are reported through BackgroundWork.
        public void Load(string? address, Action<Bitmap> onLoaded, CancellationToken cancellationToken)
        {
            background.Run(
                applicationLifetime => LoadAsync(address, onLoaded, applicationLifetime, cancellationToken),
                "Load artwork");
        }

        async Task LoadAsync(
            string? address,
            Action<Bitmap> onLoaded,
            CancellationToken applicationLifetime,
            CancellationToken requestToken)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(applicationLifetime, requestToken);

            var bytes = await downloader.DownloadAsync(address, linked.Token);
            if (bytes == null)
                return;

            using var stream = new MemoryStream(bytes, writable: false);
            Bitmap bitmap;
            try
            {
                bitmap = Bitmap.DecodeToWidth(stream, DecodeWidthPixels);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException)
            {
                logger.LogDebug(exception, "The artwork could not be decoded.");
                return;
            }

            if (linked.IsCancellationRequested)
            {
                bitmap.Dispose();
                return;
            }

            onLoaded(bitmap);
        }
    }
}
