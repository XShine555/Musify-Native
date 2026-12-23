using Musify.Native.Core.PlayBack.Audio;

namespace Musify.Native.VisualTests.Support
{
    sealed class InMemoryAudioPreferencesStore : IAudioPreferencesStore
    {
        AudioPreferences _current = AudioPreferences.Default;

        public AudioPreferences Load() => _current;

        public void Save(AudioPreferences preferences) => _current = preferences;
    }
}
