using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Services.Caching
{
    public sealed class FileResponseStore
    {
        const int WritesPerPrune = 32;

        const double PruneTargetRatio = 0.8;

        const int HashCharacters = 32;

        readonly string _directory;

        readonly long _maximumBytes;

        readonly TimeProvider _time;

        readonly ILogger<FileResponseStore> _logger;

        readonly Lock _sync = new Lock();

        int _writesSincePrune;

        public FileResponseStore(
            string directory,
            long maximumBytes,
            TimeProvider time,
            ILogger<FileResponseStore> logger)
        {
            _directory = directory;
            _maximumBytes = maximumBytes;
            _time = time;
            _logger = logger;
        }

        public async Task<byte[]?> ReadAsync(string scope, string key, CancellationToken cancellationToken)
        {
            var path = PathFor(scope, key);

            try
            {
                if (!File.Exists(path))
                    return null;

                var body = await File.ReadAllBytesAsync(path, cancellationToken);
                File.SetLastWriteTimeUtc(path, _time.GetUtcNow().UtcDateTime);

                return body;
            }
            catch (IOException exception)
            {
                _logger.LogWarning(exception, "A cached response could not be read.");

                return null;
            }
            catch (UnauthorizedAccessException exception)
            {
                _logger.LogWarning(exception, "A cached response could not be read.");

                return null;
            }
        }

        public async Task WriteAsync(string scope, string key, byte[] body, CancellationToken cancellationToken)
        {
            if (body.Length > _maximumBytes)
                return;

            var path = PathFor(scope, key);
            var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? _directory);
                await File.WriteAllBytesAsync(temporaryPath, body, cancellationToken);
                File.Move(temporaryPath, path, overwrite: true);
            }
            catch (IOException exception)
            {
                _logger.LogWarning(exception, "A response could not be cached.");
                DeleteQuietly(temporaryPath);

                return;
            }
            catch (UnauthorizedAccessException exception)
            {
                _logger.LogWarning(exception, "A response could not be cached.");
                DeleteQuietly(temporaryPath);

                return;
            }

            PruneWhenDue();
        }

        public void DeleteScope(string scope)
        {
            var path = ScopeDirectory(scope);

            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, recursive: true);
            }
            catch (IOException exception)
            {
                _logger.LogWarning(exception, "A cache scope could not be deleted.");
            }
            catch (UnauthorizedAccessException exception)
            {
                _logger.LogWarning(exception, "A cache scope could not be deleted.");
            }
        }

        static string Hash(string value) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..HashCharacters];

        static void DeleteQuietly(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                return;
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }
        }

        string ScopeDirectory(string scope) => Path.Combine(_directory, Hash(scope));

        string PathFor(string scope, string key) => Path.Combine(ScopeDirectory(scope), $"{Hash(key)}.bin");

        void PruneWhenDue()
        {
            lock (_sync)
            {
                if (++_writesSincePrune < WritesPerPrune)
                    return;

                _writesSincePrune = 0;
            }

            Prune();
        }

        void Prune()
        {
            try
            {
                var files = new DirectoryInfo(_directory)
                    .EnumerateFiles("*.bin", SearchOption.AllDirectories)
                    .OrderBy(file => file.LastWriteTimeUtc)
                    .ToList();
                var totalBytes = files.Sum(file => file.Length);
                if (totalBytes <= _maximumBytes)
                    return;

                var targetBytes = (long)(_maximumBytes * PruneTargetRatio);
                foreach (var file in files)
                {
                    if (totalBytes <= targetBytes)
                        break;

                    totalBytes -= file.Length;
                    file.Delete();
                }
            }
            catch (IOException exception)
            {
                _logger.LogWarning(exception, "The response cache could not be trimmed.");
            }
            catch (UnauthorizedAccessException exception)
            {
                _logger.LogWarning(exception, "The response cache could not be trimmed.");
            }
        }
    }
}
