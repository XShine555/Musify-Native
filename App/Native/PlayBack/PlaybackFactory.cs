#if ANDROID
using Native.Platforms.Android;
#else
using Native.Platforms.Desktop;
#endif
using Native.Core.PlayBack;

namespace Native.PlayBack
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
