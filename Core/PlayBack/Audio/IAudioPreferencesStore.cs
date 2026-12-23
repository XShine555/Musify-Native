namespace Musify.Native.Core.PlayBack.Audio
{
    public interface IAudioPreferencesStore
    {
        AudioPreferences Load();

        void Save(AudioPreferences preferences);
    }
}
