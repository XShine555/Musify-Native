using Android.Graphics;

namespace Musify.Native.Platforms.Android
{
    public static class EmptyCoverArtwork
    {
        const int SizePixels = 512;

        const float IconShare = 0.35f;

        const float GlyphViewport = 24f;

        static readonly Lazy<Bitmap> _bitmap = new Lazy<Bitmap>(Create);

        public static Bitmap Bitmap => _bitmap.Value;

        static Bitmap Create()
        {
            var bitmap = Bitmap.CreateBitmap(SizePixels, SizePixels, Bitmap.Config.Argb8888 ?? throw new InvalidOperationException("The bitmap format is not available."))
                ?? throw new InvalidOperationException("The empty cover bitmap could not be created.");
            using var canvas = new Canvas(bitmap);
            canvas.DrawColor(Color.Argb(255, 0x2A, 0x2A, 0x30));

            using var paint = new Paint(PaintFlags.AntiAlias) { Color = Color.White };
            var glyphPixels = SizePixels * IconShare;
            var scale = glyphPixels / GlyphViewport;
            var origin = (SizePixels - glyphPixels) / 2f;

            canvas.DrawCircle(origin + 10f * scale, origin + 17f * scale, 4f * scale, paint);

            using var flag = new global::Android.Graphics.Path();
            flag.MoveTo(origin + 12f * scale, origin + 3f * scale);
            flag.LineTo(origin + 12f * scale, origin + 17f * scale);
            flag.LineTo(origin + 14f * scale, origin + 17f * scale);
            flag.LineTo(origin + 14f * scale, origin + 7f * scale);
            flag.LineTo(origin + 18f * scale, origin + 7f * scale);
            flag.LineTo(origin + 18f * scale, origin + 3f * scale);
            flag.Close();
            canvas.DrawPath(flag, paint);

            return bitmap;
        }
    }
}
