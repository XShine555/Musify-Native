using Musify.Native.Core.PlayBack.Audio;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class MemoryAudioPreferencesStore(AudioPreferences initial) : IAudioPreferencesStore
    {
        public MemoryAudioPreferencesStore()
            : this(AudioPreferences.Default)
        {
        }

        public AudioPreferences Current { get; private set; } = initial;

        public AudioPreferences Load() => Current;

        public void Save(AudioPreferences preferences) => Current = preferences;
    }
}
