#if ANDROID
using Native.Platforms.Android;
#else
using Native.Platforms.Desktop;
#endif
using Native.Core.Services.Session;

namespace Native.Services
{
    public static class SecureSessionStoreFactory
    {
        /// <summary>
        /// Android uses the Keystore, Windows DPAPI, macOS the Keychain, and Linux the Secret Service (libsecret).
        /// Any other platform keeps the session in memory rather than writing it unprotected.
        /// </summary>
        public static ISecureSessionStore Create()
        {
#if ANDROID
            return new AndroidKeystoreSessionStore();
#else
            if (OperatingSystem.IsWindows())
                return new WindowsDpapiSessionStore(path: null);
            if (OperatingSystem.IsMacOS())
                return new MacKeychainSessionStore();
            if (OperatingSystem.IsLinux())
                return new LibsecretSessionStore();

            return new NullSessionStore();
#endif
        }
    }
}
