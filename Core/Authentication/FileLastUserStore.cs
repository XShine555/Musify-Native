using System.Text.Json;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Authentication
{
    public sealed class FileLastUserStore(string path, ILogger<FileLastUserStore> logger) : ILastUserStore
    {
        public async Task<AuthenticatedUser?> LoadAsync(CancellationToken cancellationToken)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                await using var stream = File.OpenRead(path);

                return await JsonSerializer.DeserializeAsync(
                    stream,
                    LastUserJsonContext.Default.AuthenticatedUser,
                    cancellationToken);
            }
            catch (IOException exception)
            {
                logger.LogWarning(exception, "The last signed-in user could not be read.");

                return null;
            }
            catch (JsonException exception)
            {
                logger.LogWarning(exception, "The last signed-in user file is not valid.");

                return null;
            }
            catch (UnauthorizedAccessException exception)
            {
                logger.LogWarning(exception, "The last signed-in user could not be read.");

                return null;
            }
        }

        public async Task SaveAsync(AuthenticatedUser user, CancellationToken cancellationToken)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);
                await using var stream = File.Create(path);
                await JsonSerializer.SerializeAsync(
                    stream,
                    user,
                    LastUserJsonContext.Default.AuthenticatedUser,
                    cancellationToken);
            }
            catch (IOException exception)
            {
                logger.LogWarning(exception, "The last signed-in user could not be saved.");
            }
            catch (UnauthorizedAccessException exception)
            {
                logger.LogWarning(exception, "The last signed-in user could not be saved.");
            }
        }

        public Task ClearAsync(CancellationToken cancellationToken)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException exception)
            {
                logger.LogWarning(exception, "The last signed-in user could not be cleared.");
            }
            catch (UnauthorizedAccessException exception)
            {
                logger.LogWarning(exception, "The last signed-in user could not be cleared.");
            }

            return Task.CompletedTask;
        }
    }
}
