using Android.Graphics;

namespace Musify.Native.Platforms.Android
{
    public static class SessionArtwork
    {
        const int MaximumSizePixels = 512;

        const int JpegQuality = 88;

        static readonly Lazy<byte[]> _empty = new Lazy<byte[]>(() => Encode(EmptyCoverArtwork.Bitmap));

        public static byte[] Empty => _empty.Value;

        public static byte[]? Prepare(byte[] image)
        {
            using var original = BitmapFactory.DecodeByteArray(image, 0, image.Length);
            if (original == null)
                return null;

            var largestSide = Math.Max(original.Width, original.Height);
            if (largestSide <= MaximumSizePixels)
                return Encode(original);

            var scale = (double)MaximumSizePixels / largestSide;
            using var reduced = Bitmap.CreateScaledBitmap(
                original,
                Math.Max(1, (int)(original.Width * scale)),
                Math.Max(1, (int)(original.Height * scale)),
                filter: true);

            return reduced == null ? null : Encode(reduced);
        }

        static byte[] Encode(Bitmap bitmap)
        {
            using var output = new MemoryStream();
            var format = Bitmap.CompressFormat.Jpeg
                ?? throw new InvalidOperationException("The JPEG format is not available.");
            bitmap.Compress(format, JpegQuality, output);

            return output.ToArray();
        }
    }
}
