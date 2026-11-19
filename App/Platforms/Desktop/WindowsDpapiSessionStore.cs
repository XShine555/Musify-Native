using Microsoft.Extensions.Logging;
#if !ANDROID
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Platforms.Desktop
{
    /// <summary>
    /// Protects the session value with Windows DPAPI (current-user scope) and stores the blob under %LOCALAPPDATA%.
    /// The blob can only be decrypted by the same Windows user on the same machine.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public sealed class WindowsDpapiSessionStore : ISecureSessionStore
    {
        static readonly byte[] _entropy = Encoding.UTF8.GetBytes("Musify.Native.Session.v1");

        readonly string _path;

        readonly ILogger<WindowsDpapiSessionStore> _logger;

        public WindowsDpapiSessionStore(string? path, ILogger<WindowsDpapiSessionStore> logger)
        {
            _logger = logger;
            _path = path ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Musify", "session.bin");
        }

        public async ValueTask<string?> LoadAsync(CancellationToken cancellationToken)
        {
            try
            {
                if (!File.Exists(_path))
                {
                    return null;
                }

                var protectedBytes = await File.ReadAllBytesAsync(_path, cancellationToken);
                var plaintext = ProtectedData.Unprotect(protectedBytes, _entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plaintext);
            }
            catch (Exception exception)
                when (exception is CryptographicException
                    || exception is IOException
                    || exception is UnauthorizedAccessException)
            {
                _logger.LogWarning(
                    "Session store could not read the stored session: {ExceptionType}",
                    exception.GetType().Name);

                await ClearAsync(CancellationToken.None);

                return null;
            }
        }

        public async ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken)
        {
            var temporaryPath = _path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                var protectedBytes = ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(value),
                    _entropy,
                    DataProtectionScope.CurrentUser);
                await File.WriteAllBytesAsync(temporaryPath, protectedBytes, cancellationToken);
                File.Move(temporaryPath, _path, overwrite: true);

                return true;
            }
            catch (Exception exception)
                when (exception is CryptographicException
                    || exception is IOException
                    || exception is UnauthorizedAccessException)
            {
                _logger.LogWarning(
                    "Session store could not save the session: {ExceptionType}",
                    exception.GetType().Name);

                TryDelete(temporaryPath);
                return false;
            }
        }

        public ValueTask ClearAsync(CancellationToken cancellationToken)
        {
            TryDelete(_path);
            TryDelete(_path + ".tmp");

            return ValueTask.CompletedTask;
        }

        void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception exception)
                when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _logger.LogWarning(
                    "Session store could not delete a file: {ExceptionType}",
                    exception.GetType().Name);
            }
        }
    }
#endif
}
