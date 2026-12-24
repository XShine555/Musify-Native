using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class NowPlaying : ObservableObject
    {
        TrackViewModel? _currentTrack;

        double _positionSeconds;

        public event Action? CommandsChanged;

        public TrackViewModel? CurrentTrack
        {
            get => _currentTrack;
            internal set
            {
                if (SetProperty(ref _currentTrack, value))
                {
                    OnPropertyChanged(nameof(HasCurrentTrack));
                    OnPropertyChanged(nameof(CanSeek));
                    NotifyCommandsChanged();
                }
            }
        }

        public bool HasCurrentTrack => CurrentTrack != null;

        public bool CanSeek => HasCurrentTrack;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PlayBackActionText))]
        public partial bool IsPlaying { get; internal set; }

        public string PlayBackActionText => IsPlaying ? UiText.Pause : UiText.Play;

        public double PositionSeconds
        {
            get => _positionSeconds;
            private set
            {
                var previousText = PositionText;
                if (SetProperty(ref _positionSeconds, value) && PositionText != previousText)
                    OnPropertyChanged(nameof(PositionText));
            }
        }

        [ObservableProperty]
        public partial double SeekPositionSeconds { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DurationText))]
        public partial double DurationSeconds { get; internal set; }

        public string PositionText => DurationFormatter.Clock(PositionSeconds);

        public string DurationText => DurationFormatter.Clock(DurationSeconds);

        internal void ShowPosition(double positionSeconds)
        {
            PositionSeconds = positionSeconds;
            SeekPositionSeconds = positionSeconds;
        }

        internal void Clear()
        {
            IsPlaying = false;
            CurrentTrack = null;
        }

        internal void NotifyCommandsChanged() => CommandsChanged?.Invoke();
    }
}
