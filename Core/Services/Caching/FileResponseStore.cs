using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Services.Caching
{
    public sealed class FileResponseStore(
        string directory,
        long maximumBytes,
        TimeProvider time,
        ILogger<FileResponseStore> logger)
    {
        const int WritesPerPrune = 32;

        const double PruneTargetRatio = 0.8;

        const int HashCharacters = 32;

        int _writeCount;

        public async Task<byte[]?> ReadAsync(CacheKey key, CancellationToken cancellationToken)
        {
            var path = PathFor(key);

            try
            {
                if (!File.Exists(path))
                    return null;

                var body = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
                File.SetLastWriteTimeUtc(path, time.GetUtcNow().UtcDateTime);

                return body;
            }
            catch (Exception exception) when (exception.IsFileAccessFailure())
            {
                logger.LogWarning(exception, "A cached response could not be read.");

                return null;
            }
        }

        public async Task WriteAsync(CacheKey key, byte[] body, CancellationToken cancellationToken)
        {
            if (body.Length > maximumBytes)
                return;

            var path = PathFor(key);
            var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

            try
            {
                Directory.CreateDirectory(ScopeDirectory(key.Scope));
                await File.WriteAllBytesAsync(temporaryPath, body, cancellationToken).ConfigureAwait(false);
                File.SetLastWriteTimeUtc(temporaryPath, time.GetUtcNow().UtcDateTime);
                File.Move(temporaryPath, path, overwrite: true);
            }
            catch (Exception exception) when (exception.IsFileAccessFailure())
            {
                logger.LogWarning(exception, "A response could not be cached.");
            }
            finally
            {
                TryDelete(temporaryPath);
            }

            if (Interlocked.Increment(ref _writeCount) % WritesPerPrune == 0)
                Prune();
        }

        public void Delete(CacheKey key) => TryDelete(PathFor(key));

        public void DeleteScope(string scope)
        {
            var path = ScopeDirectory(scope);

            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, recursive: true);
            }
            catch (Exception exception) when (exception.IsFileAccessFailure())
            {
                logger.LogWarning(exception, "A cache scope could not be deleted.");
            }
        }

        static string Hash(string value) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..HashCharacters];

        string ScopeDirectory(string scope) => Path.Combine(directory, Hash(scope));

        string PathFor(CacheKey key) => Path.Combine(ScopeDirectory(key.Scope), $"{Hash(key.Name)}.bin");

        void Prune()
        {
            try
            {
                var files = new DirectoryInfo(directory)
                    .EnumerateFiles("*", SearchOption.AllDirectories)
                    .OrderBy(file => file.LastWriteTimeUtc)
                    .ToList();
                var totalBytes = files.Sum(file => file.Length);
                if (totalBytes <= maximumBytes)
                    return;

                var targetBytes = (long)(maximumBytes * PruneTargetRatio);
                foreach (var file in files)
                {
                    if (totalBytes <= targetBytes)
                        return;

                    if (TryDelete(file.FullName))
                        totalBytes -= file.Length;
                }
            }
            catch (Exception exception) when (exception.IsFileAccessFailure())
            {
                logger.LogWarning(exception, "The response cache could not be trimmed.");
            }
        }

        bool TryDelete(string path)
        {
            try
            {
                File.Delete(path);

                return true;
            }
            catch (Exception exception) when (exception.IsFileAccessFailure())
            {
                logger.LogDebug(exception, "A cache file could not be deleted.");

                return false;
            }
        }
    }
}
