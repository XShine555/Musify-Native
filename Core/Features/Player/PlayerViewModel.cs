using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Features.Player
{
    /// <summary>Player bar and now-playing state and transport commands, backed by the playback coordinator.</summary>
    public sealed class PlayerViewModel : ObservableObject
    {
        readonly PlaybackCoordinator _playback;

        public PlayerViewModel(PlaybackCoordinator playback)
        {
            _playback = playback;

            PlayPauseCommand = new Musify.Native.Core.Shared.AsyncRelayCommand(
                () => _playback.TogglePlaybackAsync(),
                () => _playback.CurrentTrack != null && _playback.CanControlPlayback);
            PreviousCommand = new Musify.Native.Core.Shared.AsyncRelayCommand(
                () => _playback.PlayPreviousAsync(),
                () => _playback.IsSignedIn && _playback.CanControlPlayback && _playback.CurrentQueue.Count > 0);
            NextCommand = new Musify.Native.Core.Shared.AsyncRelayCommand(
                () => _playback.PlayNextAsync(),
                () => _playback.IsSignedIn && _playback.CanControlPlayback && _playback.CurrentQueue.Count > 0);
            ToggleShuffleCommand = new Musify.Native.Core.Shared.AsyncRelayCommand(
                () => _playback.ToggleShuffleAsync(),
                () => _playback.IsSignedIn && _playback.CanControlPlayback);
            ToggleRepeatCommand = new Musify.Native.Core.Shared.AsyncRelayCommand(
                () => _playback.ToggleRepeatAsync(),
                () => _playback.IsSignedIn && _playback.CanControlPlayback);
            SeekCommand = new Musify.Native.Core.Shared.AsyncRelayCommand(
                () => SeekAsync(SeekPositionSeconds, cancellationToken: CancellationToken.None),
                () => _playback.CanSeek);
            TakeOverPlaybackCommand = new Musify.Native.Core.Shared.AsyncRelayCommand(
                () => _playback.TakeOverPlaybackAsync(),
                () => _playback.CanTakeOver);

            _playback.CommandsChanged += NotifyCommands;
            _playback.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);
        }

        public Musify.Native.Core.Shared.AsyncRelayCommand PlayPauseCommand { get; }

        public Musify.Native.Core.Shared.AsyncRelayCommand PreviousCommand { get; }

        public Musify.Native.Core.Shared.AsyncRelayCommand NextCommand { get; }

        public Musify.Native.Core.Shared.AsyncRelayCommand ToggleShuffleCommand { get; }

        public Musify.Native.Core.Shared.AsyncRelayCommand ToggleRepeatCommand { get; }

        public Musify.Native.Core.Shared.AsyncRelayCommand SeekCommand { get; }

        public Musify.Native.Core.Shared.AsyncRelayCommand TakeOverPlaybackCommand { get; }

        public TrackViewModel? CurrentTrack => _playback.CurrentTrack;

        public bool HasCurrentTrack => _playback.HasCurrentTrack;

        public bool IsPlaying => _playback.IsPlaying;

        public string PlaybackActionText => _playback.PlaybackActionText;

        public bool IsShuffle => _playback.IsShuffle;

        public bool IsRepeat => _playback.IsRepeat;

        public bool IsSignedIn => _playback.IsSignedIn;

        public bool CanSeek => _playback.CanSeek;

        public bool CanTakeOver => _playback.CanTakeOver;

        public bool IsPlaybackOwnedByThisDevice => _playback.IsPlaybackOwnedByThisDevice;

        public bool IsPlayingOnAnotherDevice => _playback.IsPlayingOnAnotherDevice;

        public double Volume
        {
            get => _playback.Volume;
            set => _playback.Volume = value;
        }

        public double PositionSeconds => _playback.PositionSeconds;

        public double DurationSeconds => _playback.DurationSeconds;

        public string PositionText => _playback.PositionText;

        public string DurationText => _playback.DurationText;

        public double SeekPositionSeconds
        {
            get => _playback.SeekPositionSeconds;
            set => _playback.SeekPositionSeconds = value;
        }

        public void Seek(double positionSeconds) =>
            _ = _playback.SeekAsync(positionSeconds, cancellationToken: CancellationToken.None);

        public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken) =>
            _playback.SeekAsync(positionSeconds, cancellationToken);

        /// <summary>Re-evaluates commands that depend on the account; called when the signed-in user changes.</summary>
        public void NotifyAccountChanged()
        {
            OnPropertyChanged(nameof(IsSignedIn));
            NotifyCommands();
        }

        void NotifyCommands()
        {
            SeekCommand.NotifyCanExecuteChanged();
            PlayPauseCommand.NotifyCanExecuteChanged();
            PreviousCommand.NotifyCanExecuteChanged();
            NextCommand.NotifyCanExecuteChanged();
            ToggleShuffleCommand.NotifyCanExecuteChanged();
            ToggleRepeatCommand.NotifyCanExecuteChanged();
            TakeOverPlaybackCommand.NotifyCanExecuteChanged();
        }
    }
}
