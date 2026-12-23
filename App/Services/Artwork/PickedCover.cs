using Avalonia.Media.Imaging;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Services.Artwork
{
    public sealed record PickedCover(UploadAsset Asset, Bitmap Preview);
}
