#if ANDROID
using Musify.Native.Platforms.Android;
#else
using Musify.Native.Platforms.Desktop;
#endif
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Playback;

namespace Musify.Native.Playback
{
    public static class PlaybackFactory
    {
        public static IMediaPlayback Create(ILoggerFactory loggerFactory, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(loggerFactory);

            var engine = CreateEngine(loggerFactory);
            var traceLogger = loggerFactory.CreateLogger<TracingMediaPlayback>();

            return traceLogger.IsEnabled(LogLevel.Debug)
                ? new TracingMediaPlayback(engine, timeProvider, traceLogger)
                : engine;
        }

        static IMediaPlayback CreateEngine(ILoggerFactory loggerFactory)
        {
#if ANDROID
            return new AndroidMediaPlayback();
#else
            return new VlcMediaPlayback(loggerFactory.CreateLogger<VlcMediaPlayback>());
#endif
        }
    }
}
