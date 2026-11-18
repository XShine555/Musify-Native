#if !ANDROID
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Native.Core.Services.Session;

namespace Native.Platforms.Desktop
{
    /// <summary>
    /// Stores the session value as a generic password in the macOS login Keychain, readable only while the device is unlocked
    /// and never migrated to another device. Uses Security.framework directly so the secret never appears on a command line.
    /// </summary>
    [SupportedOSPlatform("macos")]
    public sealed class MacKeychainSessionStore : ISecureSessionStore
    {
        private const string CoreFoundationPath = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

        private const string SecurityPath = "/System/Library/Frameworks/Security.framework/Security";

        private const uint Utf8Encoding = 0x08000100;

        private const int Success = 0;

        private const int ItemNotFound = -25300;

        private const string ServiceName = "com.musify.app";

        private const string AccountName = "session";

        private static readonly SemaphoreSlim Gate = new(1, 1);

        public async ValueTask<string?> LoadAsync(CancellationToken cancellationToken)
        {
            await Gate.WaitAsync(cancellationToken);
            try
            {
                return await Task.Run(Read, cancellationToken);
            }
            finally
            {
                Gate.Release();
            }
        }

        public async ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken)
        {
            await Gate.WaitAsync(cancellationToken);
            try
            {
                return await Task.Run(() => Write(value), cancellationToken);
            }
            finally
            {
                Gate.Release();
            }
        }

        public async ValueTask ClearAsync(CancellationToken cancellationToken)
        {
            await Gate.WaitAsync(cancellationToken);
            try
            {
                await Task.Run(Delete, cancellationToken);
            }
            finally
            {
                Gate.Release();
            }
        }

        private static string? Read()
        {
            var references = new List<IntPtr>();
            try
            {
                var constants = KeychainConstants.Load();
                var query = CreateIdentityQuery(constants, references);
                CFDictionarySetValue(query, constants.ReturnData, constants.True);
                CFDictionarySetValue(query, constants.MatchLimit, constants.MatchLimitOne);

                var status = SecItemCopyMatching(query, out var result);
                if (status == ItemNotFound)
                {
                    return null;
                }

                if (status != Success || result == IntPtr.Zero)
                {
                    Log($"read failed with status {status}");
                    return null;
                }

                references.Add(result);
                var length = (int)CFDataGetLength(result);
                var bytes = new byte[length];
                Marshal.Copy(CFDataGetBytePtr(result), bytes, 0, length);
                return Encoding.UTF8.GetString(bytes);
            }
            catch (Exception exception)
                when (exception is DllNotFoundException or EntryPointNotFoundException or ArgumentException)
            {
                Log(exception.GetType().Name);
                return null;
            }
            finally
            {
                Release(references);
            }
        }

        private static bool Write(string value)
        {
            var references = new List<IntPtr>();
            try
            {
                var constants = KeychainConstants.Load();
                SecItemDelete(CreateIdentityQuery(constants, references));

                var attributes = CreateIdentityQuery(constants, references);
                var data = Encoding.UTF8.GetBytes(value);
                var dataReference = CFDataCreate(IntPtr.Zero, data, data.Length);
                references.Add(dataReference);
                CFDictionarySetValue(attributes, constants.ValueData, dataReference);
                CFDictionarySetValue(attributes, constants.Accessible, constants.AccessibleWhenUnlockedThisDeviceOnly);

                var status = SecItemAdd(attributes, out var result);
                if (result != IntPtr.Zero)
                {
                    references.Add(result);
                }

                if (status != Success)
                {
                    Log($"save failed with status {status}");
                }

                return status == Success;
            }
            catch (Exception exception)
                when (exception is DllNotFoundException or EntryPointNotFoundException or ArgumentException)
            {
                Log(exception.GetType().Name);
                return false;
            }
            finally
            {
                Release(references);
            }
        }

        private static void Delete()
        {
            var references = new List<IntPtr>();
            try
            {
                var constants = KeychainConstants.Load();
                var status = SecItemDelete(CreateIdentityQuery(constants, references));
                if (status != Success && status != ItemNotFound)
                {
                    Log($"delete failed with status {status}");
                }
            }
            catch (Exception exception)
                when (exception is DllNotFoundException or EntryPointNotFoundException or ArgumentException)
            {
                Log(exception.GetType().Name);
            }
            finally
            {
                Release(references);
            }
        }

        private static IntPtr CreateIdentityQuery(KeychainConstants constants, List<IntPtr> references)
        {
            var dictionary = CFDictionaryCreateMutable(IntPtr.Zero, 0, constants.KeyCallbacks, constants.ValueCallbacks);
            references.Add(dictionary);
            CFDictionarySetValue(dictionary, constants.Class, constants.ClassGenericPassword);
            CFDictionarySetValue(dictionary, constants.Service, CreateString(ServiceName, references));
            CFDictionarySetValue(dictionary, constants.Account, CreateString(AccountName, references));
            return dictionary;
        }

        private static IntPtr CreateString(string value, List<IntPtr> references)
        {
            var bytes = Encoding.UTF8.GetBytes(value + "\0");
            var reference = CFStringCreateWithCString(IntPtr.Zero, bytes, Utf8Encoding);
            references.Add(reference);
            return reference;
        }

        private static void Release(List<IntPtr> references)
        {
            foreach (var reference in references)
            {
                if (reference != IntPtr.Zero)
                {
                    CFRelease(reference);
                }
            }
        }

        private static void Log(string detail) =>
            System.Diagnostics.Debug.WriteLine($"Musify Keychain session store: {detail}");

        private sealed record KeychainConstants(
            IntPtr KeyCallbacks, IntPtr ValueCallbacks, IntPtr True, IntPtr Class, IntPtr ClassGenericPassword,
            IntPtr Service, IntPtr Account, IntPtr ValueData, IntPtr ReturnData, IntPtr MatchLimit, IntPtr MatchLimitOne,
            IntPtr Accessible, IntPtr AccessibleWhenUnlockedThisDeviceOnly)
        {
            private static KeychainConstants? _cached;

            public static KeychainConstants Load()
            {
                if (_cached != null)
                {
                    return _cached;
                }

                var coreFoundation = NativeLibrary.Load(CoreFoundationPath);
                var security = NativeLibrary.Load(SecurityPath);

                // The framework constants are exported pointer variables; the callback tables are passed by address.
                IntPtr Value(IntPtr library, string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(library, name));

                return _cached = new KeychainConstants(
                    NativeLibrary.GetExport(coreFoundation, "kCFTypeDictionaryKeyCallBacks"),
                    NativeLibrary.GetExport(coreFoundation, "kCFTypeDictionaryValueCallBacks"),
                    Value(coreFoundation, "kCFBooleanTrue"),
                    Value(security, "kSecClass"),
                    Value(security, "kSecClassGenericPassword"),
                    Value(security, "kSecAttrService"),
                    Value(security, "kSecAttrAccount"),
                    Value(security, "kSecValueData"),
                    Value(security, "kSecReturnData"),
                    Value(security, "kSecMatchLimit"),
                    Value(security, "kSecMatchLimitOne"),
                    Value(security, "kSecAttrAccessible"),
                    Value(security, "kSecAttrAccessibleWhenUnlockedThisDeviceOnly"));
            }
        }

        [DllImport(CoreFoundationPath)]
        private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, byte[] cString, uint encoding);

        [DllImport(CoreFoundationPath)]
        private static extern IntPtr CFDataCreate(IntPtr allocator, byte[] bytes, nint length);

        [DllImport(CoreFoundationPath)]
        private static extern nint CFDataGetLength(IntPtr data);

        [DllImport(CoreFoundationPath)]
        private static extern IntPtr CFDataGetBytePtr(IntPtr data);

        [DllImport(CoreFoundationPath)]
        private static extern IntPtr CFDictionaryCreateMutable(
            IntPtr allocator,
            nint capacity,
            IntPtr keyCallbacks,
            IntPtr valueCallbacks);

        [DllImport(CoreFoundationPath)]
        private static extern void CFDictionarySetValue(IntPtr dictionary, IntPtr key, IntPtr value);

        [DllImport(CoreFoundationPath)]
        private static extern void CFRelease(IntPtr reference);

        [DllImport(SecurityPath)]
        private static extern int SecItemAdd(IntPtr attributes, out IntPtr result);

        [DllImport(SecurityPath)]
        private static extern int SecItemCopyMatching(IntPtr query, out IntPtr result);

        [DllImport(SecurityPath)]
        private static extern int SecItemDelete(IntPtr query);
    }
#endif
}
