using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.PlayBack;

namespace Musify.Native.PlayBack
{
    public static class MediaEngineRegistration
    {
        public static void AddMediaEngine<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TEngine>(
            this IServiceCollection services)
            where TEngine : class, IMediaPlayBack
        {
            services.AddSingleton<TEngine>();
            services.AddSingleton<IMediaPlayBack>(provider => Trace(
                provider.GetRequiredService<TEngine>(),
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<ILogger<TracingMediaPlayBack>>()));
        }

        static IMediaPlayBack Trace(
            IMediaPlayBack engine,
            TimeProvider timeProvider,
            ILogger<TracingMediaPlayBack> logger) =>
            logger.IsEnabled(LogLevel.Debug) ? new TracingMediaPlayBack(engine, timeProvider, logger) : engine;
    }
}
