using Avalonia.Media.Imaging;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Services.Artwork
{
    public static class CoverPreviewLoader
    {
        // The largest cover preview is 200 device-independent pixels, so this keeps it sharp on dense screens.
        const int PreviewDecodeWidthPixels = 512;

        // Reading and decoding a picked image is slow for large files, so both run off the UI thread. The caller
        // owns and disposes the bitmap.
        public static Task<Bitmap> LoadAsync(UploadAsset asset, CancellationToken cancellationToken) =>
            Task.Run(
                async () =>
                {
                    await using var stream = await asset.OpenRead();

                    return Bitmap.DecodeToWidth(stream, PreviewDecodeWidthPixels);
                },
                cancellationToken);
    }
}
