using System.Text.Json;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.PlayBack.Audio
{
    public sealed class FileAudioPreferencesStore : IAudioPreferencesStore, IDisposable
    {
        static readonly TimeSpan _saveDelay = TimeSpan.FromMilliseconds(500);

        readonly string _path;

        readonly ILogger<FileAudioPreferencesStore> _logger;

        readonly Lock _gate = new Lock();

        readonly ITimer _saveTimer;

        AudioPreferences? _unsaved;

        public FileAudioPreferencesStore(string path, TimeProvider time, ILogger<FileAudioPreferencesStore> logger)
        {
            _path = path;
            _logger = logger;
            _saveTimer = time.CreateTimer(
                _ => WriteUnsaved(),
                state: null,
                Timeout.InfiniteTimeSpan,
                Timeout.InfiniteTimeSpan);
        }

        public AudioPreferences Load()
        {
            try
            {
                if (!File.Exists(_path))
                    return AudioPreferences.Default;

                var stored = JsonSerializer.Deserialize(
                    File.ReadAllBytes(_path),
                    AudioPreferencesJsonContext.Default.AudioPreferences);

                return stored?.Normalize() ?? AudioPreferences.Default;
            }
            catch (Exception exception) when (exception is JsonException || exception.IsFileAccessFailure())
            {
                _logger.LogWarning(exception, "The stored audio preferences could not be read.");

                return AudioPreferences.Default;
            }
        }

        public void Save(AudioPreferences preferences)
        {
            lock (_gate)
                _unsaved = preferences.Normalize();

            _saveTimer.Change(_saveDelay, Timeout.InfiniteTimeSpan);
        }

        public void Dispose()
        {
            _saveTimer.Dispose();
            WriteUnsaved();
        }

        void WriteUnsaved()
        {
            lock (_gate)
            {
                if (_unsaved == null)
                    return;

                TryWrite(_unsaved);
                _unsaved = null;
            }
        }

        void TryWrite(AudioPreferences preferences)
        {
            try
            {
                var directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllBytes(
                    _path,
                    JsonSerializer.SerializeToUtf8Bytes(
                        preferences,
                        AudioPreferencesJsonContext.Default.AudioPreferences));
            }
            catch (Exception exception) when (exception.IsFileAccessFailure())
            {
                _logger.LogWarning(exception, "The audio preferences could not be saved.");
            }
        }
    }
}
