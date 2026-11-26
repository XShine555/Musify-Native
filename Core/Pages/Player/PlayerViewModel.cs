using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Player
{
    public sealed class PlayerViewModel : ObservableObject
    {
        readonly PlaybackCoordinator _playback;

        public PlayerViewModel(PlaybackCoordinator playback)
        {
            _playback = playback;

            PlayPauseCommand = new AsyncRelayCommand(
                () => _playback.TogglePlaybackAsync(),
                () => _playback.CurrentTrack != null && _playback.CanControlPlayback);
            PreviousCommand = new AsyncRelayCommand(
                () => _playback.PlayPreviousAsync(),
                () => _playback.IsSignedIn && _playback.CanControlPlayback && _playback.CurrentQueue.Count > 0);
            NextCommand = new AsyncRelayCommand(
                () => _playback.PlayNextAsync(),
                () => _playback.IsSignedIn && _playback.CanControlPlayback && _playback.CurrentQueue.Count > 0);
            ToggleShuffleCommand = new AsyncRelayCommand(
                () => _playback.ToggleShuffleAsync(),
                () => _playback.IsSignedIn && _playback.CanControlPlayback);
            ToggleRepeatCommand = new AsyncRelayCommand(
                () => _playback.ToggleRepeatAsync(),
                () => _playback.IsSignedIn && _playback.CanControlPlayback);
            SeekCommand = new AsyncRelayCommand(
                cancellationToken => SeekAsync(SeekPositionSeconds, cancellationToken),
                () => _playback.CanSeek);
            TakeOverPlaybackCommand = new AsyncRelayCommand(
                () => _playback.TakeOverPlaybackAsync(),
                () => _playback.CanTakeOver);
            RefreshDevicesCommand = new RelayCommand(_playback.RequestDevicesRefresh);
            ToggleMuteCommand = new RelayCommand(_playback.ToggleMute);
            TransferPlaybackCommand = new AsyncRelayCommand<PlaybackDeviceViewModel>(
                device => device == null ? Task.CompletedTask : _playback.TransferPlaybackAsync(device.Id));

            _playback.CommandsChanged += NotifyCommands;
            _playback.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);
        }

        // Diagnostics: the view reports when the play button input was handled and how long it waited in the OS queue.
        public void TracePlayPauseInput(TimeSpan inputQueueDelay) => _playback.TraceButtonInput("Play/pause button", inputQueueDelay);

        public AsyncRelayCommand PlayPauseCommand { get; }

        public AsyncRelayCommand PreviousCommand { get; }

        public AsyncRelayCommand NextCommand { get; }

        public AsyncRelayCommand ToggleShuffleCommand { get; }

        public AsyncRelayCommand ToggleRepeatCommand { get; }

        public AsyncRelayCommand SeekCommand { get; }

        public AsyncRelayCommand TakeOverPlaybackCommand { get; }

        public RelayCommand RefreshDevicesCommand { get; }

        public RelayCommand ToggleMuteCommand { get; }

        public AsyncRelayCommand<PlaybackDeviceViewModel> TransferPlaybackCommand { get; }

        public ObservableCollection<PlaybackDeviceViewModel> OtherDevices => _playback.OtherDevices;

        public bool CanChoosePlaybackDevice => _playback.CanChoosePlaybackDevice;

        public bool HasOtherDevices => _playback.HasOtherDevices;

        public bool HasActiveDevice => _playback.HasActiveDevice;

        public string ActiveDeviceName => _playback.ActiveDeviceName;

        public string ActiveDeviceDetail => _playback.ActiveDeviceDetail;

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

        public bool IsMuted => _playback.IsMuted;

        public double VolumeLevel
        {
            get => _playback.VolumeLevel;
            set => _playback.VolumeLevel = value;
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

        public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken) =>
            _playback.SeekAsync(positionSeconds, cancellationToken);

        public void NotifyAccountChanged()
        {
            OnPropertyChanged(nameof(IsSignedIn));
            OnPropertyChanged(nameof(CanChoosePlaybackDevice));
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
