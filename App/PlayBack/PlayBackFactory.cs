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
        public static IMediaPlayBack Create(ILoggerFactory loggerFactory, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(loggerFactory);

            var engine = CreateEngine(loggerFactory);
            var traceLogger = loggerFactory.CreateLogger<TracingMediaPlayBack>();

            return traceLogger.IsEnabled(LogLevel.Debug)
                ? new TracingMediaPlayBack(engine, timeProvider, traceLogger)
                : engine;
        }

        static IMediaPlayBack CreateEngine(ILoggerFactory loggerFactory)
        {
#if ANDROID
            return new AndroidMediaPlayBack(loggerFactory.CreateLogger<AndroidMediaPlayBack>());
#else
            return new VlcMediaPlayBack(loggerFactory.CreateLogger<VlcMediaPlayBack>());
#endif
        }
    }
}
