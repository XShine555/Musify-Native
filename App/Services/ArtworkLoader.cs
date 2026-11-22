using System.Threading.Channels;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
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

        const int MaximumConcurrentLoads = 4;

        readonly Channel<bool> _loadSlots = CreateLoadSlots();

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
            var cancellationToken = linked.Token;
            try
            {
                await _loadSlots.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    // Downloads can complete synchronously, and bitmap decoding always does.
                    await Task.Run(() => DownloadAndShowAsync(address, onLoaded, cancellationToken), cancellationToken)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _loadSlots.Writer.TryWrite(true);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("The artwork request was cancelled.");
            }
        }

        async Task DownloadAndShowAsync(
            string? address,
            Action<Bitmap> onLoaded,
            CancellationToken cancellationToken)
        {
            var bytes = await downloader.DownloadAsync(address, cancellationToken);
            if (bytes == null)
                return;

            cancellationToken.ThrowIfCancellationRequested();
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

            try
            {
                await Dispatcher.UIThread.InvokeAsync(
                    () =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        onLoaded(bitmap);
                    },
                    DispatcherPriority.Background,
                    cancellationToken);
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        static Channel<bool> CreateLoadSlots()
        {
            var slots = Channel.CreateBounded<bool>(MaximumConcurrentLoads);
            for (var index = 0; index < MaximumConcurrentLoads; index++)
                slots.Writer.TryWrite(true);

            return slots;
        }
    }
}
