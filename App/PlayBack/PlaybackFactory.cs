#if ANDROID
using Musify.Native.Platforms.Android;
#else
using Musify.Native.Platforms.Desktop;
#endif
using Musify.Native.Core.PlayBack;

namespace Musify.Native.PlayBack
{
    public static class PlaybackFactory
    {
        public static IMediaPlayback Create()
        {
#if ANDROID
            return new AndroidMediaPlayback();
#else
            return new VlcMediaPlayback();
#endif
        }
    }
}
