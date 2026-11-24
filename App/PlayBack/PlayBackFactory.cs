#if ANDROID
using Musify.Native.Platforms.Android;
#else
using Musify.Native.Platforms.Desktop;
#endif
using Microsoft.Extensions.Logging;
using Musify.Native.Core.PlayBack;

namespace Musify.Native.PlayBack
{
    public static class PlayBackFactory
    {
        public static IMediaPlayback Create(ILoggerFactory loggerFactory)
        {
            ArgumentNullException.ThrowIfNull(loggerFactory);

#if ANDROID
            return new AndroidMediaPlayback();
#else
            return new VlcMediaPlayback(loggerFactory.CreateLogger<VlcMediaPlayback>());
#endif
        }
    }
}
