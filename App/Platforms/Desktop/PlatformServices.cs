using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.MediaSession;
using Musify.Native.Core.Session;
using Musify.Native.Platforms.Desktop.SessionStores;
using Musify.Native.Services;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Platforms.Desktop
{
    public static class PlatformServices
    {
        public static ViewportLimits ViewportLimits => ViewportLimits.Desktop;

        public static void AddPlatformServices(IServiceCollection services)
        {
            services.AddSingleton<IAuthenticationRedirectFlow, DesktopAuthenticationRedirectFlow>();
            services.AddSingleton(provider => CreateSessionStore(provider.GetRequiredService<ILoggerFactory>()));
            services.AddSingleton(new PlayBackDeviceDescription(Environment.MachineName, PlayBackDeviceType.Desktop));
            services.AddSingleton<IMediaSessionPresenter, NoMediaSessionPresenter>();
            services.AddSingleton<IMediaPlayBack, VlcMediaPlayBack>();
        }

        static ISecureSessionStore CreateSessionStore(ILoggerFactory loggerFactory)
        {
            if (OperatingSystem.IsWindows())
                return new WindowsDpapiSessionStore(
                    AppDataPaths.Session,
                    loggerFactory.CreateLogger<WindowsDpapiSessionStore>());
            if (OperatingSystem.IsMacOS())
                return new MacKeychainSessionStore(loggerFactory.CreateLogger<MacKeychainSessionStore>());
            if (OperatingSystem.IsLinux())
                return new LibSecretSessionStore(loggerFactory.CreateLogger<LibSecretSessionStore>());

            return new NullSessionStore();
        }
    }
}
