using Android.OS;
using Microsoft.Extensions.DependencyInjection;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.MediaSession;
using Musify.Native.Core.Session;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Platforms.Android
{
    public static class PlatformServices
    {
        public static ViewportLimits ViewportLimits => ViewportLimits.Mobile;

        public static void AddPlatformServices(IServiceCollection services)
        {
            services.AddSingleton<IAuthenticationRedirectFlow, AndroidAuthenticationRedirectFlow>();
            services.AddSingleton<ISecureSessionStore, AndroidKeystoreSessionStore>();
            services.AddSingleton(new PlayBackDeviceDescription(Build.Model, PlayBackDeviceType.Mobile));
            services.AddSingleton<IMediaSessionPresenter, AndroidMediaSessionPresenter>();
            services.AddSingleton<IMediaPlayBack, AndroidMediaPlayBack>();
        }
    }
}
