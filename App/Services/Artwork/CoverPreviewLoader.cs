using Avalonia.Media.Imaging;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Services.Artwork
{
    public static class CoverPreviewLoader
    {
        const int PreviewDecodeWidthPixels = 512;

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
