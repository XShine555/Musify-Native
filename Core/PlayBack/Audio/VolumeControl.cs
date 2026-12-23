using CommunityToolkit.Mvvm.ComponentModel;

namespace Musify.Native.Core.PlayBack.Audio
{
    public sealed class VolumeControl : ObservableObject
    {
        readonly IMediaPlayBack _engine;

        readonly IAudioPreferencesStore _preferences;

        double _volume;

        bool _isMuted;

        public VolumeControl(IMediaPlayBack engine, IAudioPreferencesStore preferences)
        {
            _engine = engine;
            _preferences = preferences;

            var stored = preferences.Load();
            _volume = stored.Volume;
            _isMuted = stored.IsMuted;
            ApplyLevel();
        }

        public double Volume
        {
            get => _volume;
            set
            {
                if (SetProperty(ref _volume, Math.Clamp(value, 0, 1)))
                    OnLevelChanged();
            }
        }

        public bool IsMuted
        {
            get => _isMuted;
            private set
            {
                if (SetProperty(ref _isMuted, value))
                    OnLevelChanged();
            }
        }

        public double VolumeLevel
        {
            get => IsMuted ? 0 : Volume;
            set
            {
                Volume = value;
                if (IsMuted && Volume > 0)
                    IsMuted = false;
            }
        }

        public void ToggleMute() => IsMuted = !IsMuted;

        void OnLevelChanged()
        {
            ApplyLevel();
            _preferences.Save(new AudioPreferences(Volume, IsMuted));
            OnPropertyChanged(nameof(VolumeLevel));
        }

        void ApplyLevel() => _engine.SetVolume(VolumeLevel);
    }
}
