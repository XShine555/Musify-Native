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
    public sealed class AndroidKeystoreSessionStore(ILogger<AndroidKeystoreSessionStore> logger) : ISecureSessionStore
    {
        const string KeystoreProvider = "AndroidKeyStore";

        const string KeyAlias = "com.musify.app.session";

        const string PreferencesName = "musify_session";

        const string CiphertextKey = "ciphertext";

        const string IvKey = "iv";

        const string Transformation = "AES/GCM/NoPadding";

        const int TagLengthBits = 128;

        static readonly Lock _gate = new Lock();

        // KeyStore crypto and SharedPreferences commits block, so every operation runs off the caller's thread.
        public async ValueTask<string?> LoadAsync(CancellationToken cancellationToken) =>
            await Task.Run(Load, cancellationToken);

        public async ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken) =>
            await Task.Run(() => Save(value), cancellationToken);

        // A clear removes the stored credential, so it must not be skipped when the caller was already cancelled.
        public async ValueTask ClearAsync(CancellationToken cancellationToken) =>
            await Task.Run(Clear, CancellationToken.None);

        string? Load()
        {
            lock (_gate)
            {
                try
                {
                    var preferences = GetPreferences();
                    var ciphertextText = preferences.GetString(CiphertextKey, null);
                    var ivText = preferences.GetString(IvKey, null);
                    if (ciphertextText == null || ivText == null)
                    {
                        return null;
                    }

                    var key = GetKey(createIfMissing: false);
                    if (key == null)
                    {
                        ClearPreferences();
                        return null;
                    }

                    var cipher = Required(Cipher.GetInstance(Transformation), "Cipher.GetInstance");
                    cipher.Init(
                        CipherMode.DecryptMode,
                        key,
                        new GCMParameterSpec(TagLengthBits, Convert.FromBase64String(ivText)));
                    var plaintext = Required(cipher.DoFinal(Convert.FromBase64String(ciphertextText)), "Cipher.DoFinal");
                    return Encoding.UTF8.GetString(plaintext);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning(
                        "Session store could not decrypt the stored session: {ExceptionType}",
                        exception.GetType().Name);
                    Remove();
                    return null;
                }
            }
        }

        bool Save(string value)
        {
            lock (_gate)
            {
                try
                {
                    var key = Required(GetKey(createIfMissing: true), "KeyStore key creation");
                    var cipher = Required(Cipher.GetInstance(Transformation), "Cipher.GetInstance");
                    cipher.Init(CipherMode.EncryptMode, key);
                    var iv = Required(cipher.GetIV(), "Cipher.GetIV");
                    var ciphertext = Required(cipher.DoFinal(Encoding.UTF8.GetBytes(value)), "Cipher.DoFinal");

                    var editor = Required(GetPreferences().Edit(), "ISharedPreferences.Edit");
                    editor.PutString(CiphertextKey, Convert.ToBase64String(ciphertext));
                    editor.PutString(IvKey, Convert.ToBase64String(iv));
                    editor.Commit();

                    return true;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning(
                        "Session store could not save the session: {ExceptionType}",
                        exception.GetType().Name);
                    Remove();
                    return false;
                }
            }
        }

        void Clear()
        {
            lock (_gate)
            {
                Remove();
            }
        }

        void Remove()
        {
            try
            {
                ClearPreferences();
                var keyStore = Required(KeyStore.GetInstance(KeystoreProvider), "KeyStore.GetInstance");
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

        static void ClearPreferences()
        {
            var editor = Required(GetPreferences().Edit(), "ISharedPreferences.Edit");
            editor.Clear();
            editor.Commit();
        }

        static ISharedPreferences GetPreferences() =>
            Required(
                Application.Context.GetSharedPreferences(PreferencesName, FileCreationMode.Private),
                "Application.Context.GetSharedPreferences");

        static IKey? GetKey(bool createIfMissing)
        {
            var keyStore = Required(KeyStore.GetInstance(KeystoreProvider), "KeyStore.GetInstance");
            keyStore.Load(null);
            if (keyStore.ContainsAlias(KeyAlias))
            {
                return keyStore.GetKey(KeyAlias, null);
            }

            if (!createIfMissing)
            {
                return null;
            }

            var generator = Required(
                KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, KeystoreProvider),
                "KeyGenerator.GetInstance");
            var builder = new KeyGenParameterSpec.Builder(KeyAlias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt);
            builder.SetBlockModes(KeyProperties.BlockModeGcm);
            builder.SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone);
            builder.SetKeySize(256);
            generator.Init(Required(builder.Build(), "KeyGenParameterSpec.Builder.Build"));
            return generator.GenerateKey();
        }

        // Android bindings annotate some platform results as nullable. A null here means the platform broke its
        // contract, so the operation fails with a message instead of passing null into the cipher or preferences.
        static T Required<T>(T? value, string operation) where T : class =>
            value ?? throw new InvalidOperationException($"Android returned no value from {operation}.");
    }
#endif
}
