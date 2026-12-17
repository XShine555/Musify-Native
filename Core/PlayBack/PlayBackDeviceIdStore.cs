using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.PlayBack
{
    // The device id is not a secret, so a plain file keeps it across launches. A device that keeps its id keeps
    // ownership of the playback session after a restart instead of leaving a stale active device behind.
    public sealed class PlayBackDeviceIdStore
    {
        readonly string _path;

        readonly ILogger<PlayBackDeviceIdStore> _logger;

        public PlayBackDeviceIdStore(string path, ILogger<PlayBackDeviceIdStore> logger)
        {
            _path = path;
            _logger = logger;
        }

        public Guid LoadOrCreate()
        {
            var stored = TryRead();

            if (stored.HasValue)
                return stored.Value;

            var created = Guid.NewGuid();
            TryWrite(created);

            return created;
        }

        Guid? TryRead()
        {
            try
            {
                if (!File.Exists(_path))
                    return null;

                var text = File.ReadAllText(_path).Trim();

                if (Guid.TryParse(text, out var id) && id != Guid.Empty)
                    return id;

                _logger.LogWarning("The stored playback device id is invalid and is replaced.");
                return null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _logger.LogWarning(exception, "The stored playback device id could not be read.");
                return null;
            }
        }

        void TryWrite(Guid id)
        {
            try
            {
                var directory = Path.GetDirectoryName(_path);

                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(_path, id.ToString("D"));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _logger.LogWarning(exception, "The playback device id could not be saved; it lasts for this launch only.");
            }
        }
    }
}
