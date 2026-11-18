#if ANDROID
using Native.Platforms.Android;
#else
using Native.Platforms.Desktop;
#endif
using Native.Core.Services.Authentication;

namespace Native.Services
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
