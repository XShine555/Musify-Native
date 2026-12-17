using Musify.Native.Core.PlayBack.MediaSession;
#if ANDROID
using Musify.Native.Platforms.Android;
#endif
using Microsoft.Extensions.Logging;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.PlayBack
{
    public static class MediaSessionPresenterFactory
    {
        public static IMediaSessionPresenter Create(
            ILoggerFactory loggerFactory,
            ArtworkDownloader downloader,
            BackgroundWork background)
        {
#if ANDROID
            return new AndroidMediaSessionPresenter(
                downloader,
                background,
                loggerFactory.CreateLogger<AndroidMediaSessionPresenter>());
#else
            return new NoMediaSessionPresenter();
#endif
        }
    }
}
