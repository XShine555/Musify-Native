#if ANDROID
using Musify.Native.Platforms.Android;
#else
using Musify.Native.Platforms.Desktop;
#endif
using Musify.Native.Core.Services.Authentication;

namespace Musify.Native.Services
{
    public static class AuthenticationRedirectFlowFactory
    {
        public static IAuthenticationRedirectFlow Create()
        {
#if ANDROID
            return new AndroidAuthenticationRedirectFlow();
#else
            return new DesktopAuthenticationRedirectFlow();
#endif
        }
    }
}
