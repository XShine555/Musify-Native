using Android.Media;

namespace Musify.Native.Platforms.Android
{
    public sealed class AudioFocusListener : Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
    {
        readonly Action<AudioFocus> _onChanged;

        public AudioFocusListener(Action<AudioFocus> onChanged)
        {
            _onChanged = onChanged;
        }

        public void OnAudioFocusChange(AudioFocus focusChange) => _onChanged(focusChange);
    }
}
