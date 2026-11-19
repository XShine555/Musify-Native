#if ANDROID
using Musify.Native.Platforms.Android;
#else
using Musify.Native.Platforms.Desktop;
#endif
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Services
{
    public static class SecureSessionStoreFactory
    {
        /// <summary>
        /// Android uses the Keystore, Windows DPAPI, macOS the Keychain, and Linux the Secret Service (libsecret).
        /// Any other platform keeps the session in memory rather than writing it unprotected.
        /// </summary>
        public static ISecureSessionStore Create(ILoggerFactory loggerFactory)
        {
#if ANDROID
            return new AndroidKeystoreSessionStore(loggerFactory.CreateLogger<AndroidKeystoreSessionStore>());
#else
            if (OperatingSystem.IsWindows())
                return new WindowsDpapiSessionStore(path: null, loggerFactory.CreateLogger<WindowsDpapiSessionStore>());
            if (OperatingSystem.IsMacOS())
                return new MacKeychainSessionStore(loggerFactory.CreateLogger<MacKeychainSessionStore>());
            if (OperatingSystem.IsLinux())
                return new LibsecretSessionStore(loggerFactory.CreateLogger<LibsecretSessionStore>());

            return new NullSessionStore();
#endif
        }
    }
}
