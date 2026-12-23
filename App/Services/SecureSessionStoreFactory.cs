#if ANDROID
using Musify.Native.Platforms.Android;
#else
using Musify.Native.Platforms.Desktop.SessionStores;
#endif
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Session;

namespace Musify.Native.Services
{
    public static class SecureSessionStoreFactory
    {
        public static ISecureSessionStore Create(ILoggerFactory loggerFactory)
        {
#if ANDROID
            return new AndroidKeystoreSessionStore(loggerFactory.CreateLogger<AndroidKeystoreSessionStore>());
#else
            if (OperatingSystem.IsWindows())
                return new WindowsDpapiSessionStore(
                    AppDataPaths.Session,
                    loggerFactory.CreateLogger<WindowsDpapiSessionStore>());
            if (OperatingSystem.IsMacOS())
                return new MacKeychainSessionStore(loggerFactory.CreateLogger<MacKeychainSessionStore>());
            if (OperatingSystem.IsLinux())
                return new LibSecretSessionStore(loggerFactory.CreateLogger<LibSecretSessionStore>());

            return new NullSessionStore();
#endif
        }
    }
}
