using Avalonia.Media.Imaging;

namespace Musify.Native.Services.Artwork
{
    // Keeps a cached bitmap alive while a control shows it. UI thread only.
    public sealed class ArtworkLease : IDisposable
    {
        Action? _release;

        public ArtworkLease(Bitmap bitmap, Action release)
        {
            Bitmap = bitmap;
            _release = release;
        }

        public Bitmap Bitmap { get; }

        public void Dispose()
        {
            var release = _release;
            _release = null;
            release?.Invoke();
        }
    }
}
