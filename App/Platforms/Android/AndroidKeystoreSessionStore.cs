using Microsoft.Extensions.Logging;
#if ANDROID
using System.Text;
using Android.App;
using Android.Content;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Platforms.Android
{
    /// <summary>
    /// Encrypts the session value with a non-exportable AES-256-GCM key held in the Android Keystore
    /// (hardware-backed where the device supports it) and keeps only the ciphertext in app-private preferences.
    /// </summary>
    public sealed class AndroidKeystoreSessionStore(ILogger<AndroidKeystoreSessionStore> logger) : ISecureSessionStore
    {
        const string KeystoreProvider = "AndroidKeyStore";

        const string KeyAlias = "com.musify.app.session";

        const string PreferencesName = "musify_session";

        const string CiphertextKey = "ciphertext";

        const string IvKey = "iv";

        const string Transformation = "AES/GCM/NoPadding";

        const int TagLengthBits = 128;

        static readonly object Gate = new object();

        public ValueTask<string?> LoadAsync(CancellationToken cancellationToken)
        {
            lock (Gate)
            {
                try
                {
                    var preferences = GetPreferences();
                    var ciphertextText = preferences.GetString(CiphertextKey, null);
                    var ivText = preferences.GetString(IvKey, null);
                    if (ciphertextText == null || ivText == null)
                    {
                        return ValueTask.FromResult<string?>(null);
                    }

                    var key = GetKey(createIfMissing: false);
                    if (key == null)
                    {
                        ClearPreferences();
                        return ValueTask.FromResult<string?>(null);
                    }

                    var cipher = Cipher.GetInstance(Transformation)!;
                    cipher.Init(
                        CipherMode.DecryptMode,
                        key,
                        new GCMParameterSpec(TagLengthBits, Convert.FromBase64String(ivText)));
                    var plaintext = cipher.DoFinal(Convert.FromBase64String(ciphertextText))!;
                    return ValueTask.FromResult<string?>(Encoding.UTF8.GetString(plaintext));
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // Key invalidated (lock-screen change, restore to another device) or data corrupted: the session cannot be recovered.
                    logger.LogWarning(
                        "Session store could not decrypt the stored session: {ExceptionType}",
                        exception.GetType().Name);
                    Remove();
                    return ValueTask.FromResult<string?>(null);
                }
            }
        }

        public ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken)
        {
            lock (Gate)
            {
                try
                {
                    var key = GetKey(createIfMissing: true)!;
                    var cipher = Cipher.GetInstance(Transformation)!;
                    cipher.Init(CipherMode.EncryptMode, key);
                    var iv = cipher.GetIV()!;
                    var ciphertext = cipher.DoFinal(Encoding.UTF8.GetBytes(value))!;

                    GetPreferences().Edit()!
                        .PutString(CiphertextKey, Convert.ToBase64String(ciphertext))!
                        .PutString(IvKey, Convert.ToBase64String(iv))!
                        .Commit();

                    return ValueTask.FromResult(true);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning(
                        "Session store could not save the session: {ExceptionType}",
                        exception.GetType().Name);
                    Remove();
                    return ValueTask.FromResult(false);
                }
            }
        }

        public ValueTask ClearAsync(CancellationToken cancellationToken)
        {
            lock (Gate)
            {
                Remove();
            }

            return ValueTask.CompletedTask;
        }

        void Remove()
        {
            try
            {
                ClearPreferences();
                var keyStore = KeyStore.GetInstance(KeystoreProvider)!;
                keyStore.Load(null);
                if (keyStore.ContainsAlias(KeyAlias))
                {
                    keyStore.DeleteEntry(KeyAlias);
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning("Session store cleanup failed: {ExceptionType}", exception.GetType().Name);
            }
        }

        static void ClearPreferences() => GetPreferences().Edit()!.Clear()!.Commit();

        static ISharedPreferences GetPreferences() =>
            Application.Context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!;

        static IKey? GetKey(bool createIfMissing)
        {
            var keyStore = KeyStore.GetInstance(KeystoreProvider)!;
            keyStore.Load(null);
            if (keyStore.ContainsAlias(KeyAlias))
            {
                return keyStore.GetKey(KeyAlias, null);
            }

            if (!createIfMissing)
            {
                return null;
            }

            var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, KeystoreProvider)!;
            var spec = new KeyGenParameterSpec.Builder(KeyAlias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
                .SetBlockModes(KeyProperties.BlockModeGcm)!
                .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!
                .SetKeySize(256)!
                .Build()!;
            generator.Init(spec);
            return generator.GenerateKey();
        }
    }
#endif
}
