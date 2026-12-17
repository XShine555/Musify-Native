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
        readonly PlayBackCoordinator _playBack;

        public PlayerViewModel(PlayBackCoordinator playBack)
        {
            _playBack = playBack;

            PlayPauseCommand = new AsyncRelayCommand(
                _playBack.TogglePlayBackAsync,
                () => _playBack.CurrentTrack != null && _playBack.CanControlPlayBack);
            PreviousCommand = new AsyncRelayCommand(
                _playBack.PlayPreviousAsync,
                () => _playBack.CanControlPlayBack && _playBack.CurrentQueue.Count > 0);
            NextCommand = new AsyncRelayCommand(
                _playBack.PlayNextAsync,
                () => _playBack.CanControlPlayBack && _playBack.CurrentQueue.Count > 0);
            ToggleShuffleCommand = new AsyncRelayCommand(
                _playBack.ToggleShuffleAsync,
                () => _playBack.IsSignedIn && _playBack.CanControlPlayBack);
            ToggleRepeatCommand = new AsyncRelayCommand(
                _playBack.ToggleRepeatAsync,
                () => _playBack.IsSignedIn && _playBack.CanControlPlayBack);
            SeekCommand = new AsyncRelayCommand(
                cancellationToken => SeekAsync(SeekPositionSeconds, cancellationToken),
                () => _playBack.CanSeek);
            TakeOverPlayBackCommand = new AsyncRelayCommand(
                _playBack.TakeOverPlayBackAsync,
                () => _playBack.CanTakeOver);
            RefreshDevicesCommand = new RelayCommand(_playBack.RequestDevicesRefresh);
            ToggleMuteCommand = new RelayCommand(_playBack.ToggleMute);
            TransferPlayBackCommand = new AsyncRelayCommand<PlayBackDeviceViewModel>(
                (device, cancellationToken) => device == null
                    ? Task.CompletedTask
                    : _playBack.TransferPlayBackAsync(device.Id, cancellationToken));

            _playBack.CommandsChanged += NotifyCommands;
            _playBack.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);
        }

        public AsyncRelayCommand PlayPauseCommand { get; }

        public AsyncRelayCommand PreviousCommand { get; }

        public AsyncRelayCommand NextCommand { get; }

        public AsyncRelayCommand ToggleShuffleCommand { get; }

        public AsyncRelayCommand ToggleRepeatCommand { get; }

        public AsyncRelayCommand SeekCommand { get; }

        public AsyncRelayCommand TakeOverPlayBackCommand { get; }

        public RelayCommand RefreshDevicesCommand { get; }

        public RelayCommand ToggleMuteCommand { get; }

        public AsyncRelayCommand<PlayBackDeviceViewModel> TransferPlayBackCommand { get; }

        public ObservableCollection<PlayBackDeviceViewModel> OtherDevices => _playBack.OtherDevices;

        public bool CanChoosePlayBackDevice => _playBack.CanChoosePlayBackDevice;

        public bool HasOtherDevices => _playBack.HasOtherDevices;

        public bool IsPlayBackConnectionLost => _playBack.IsPlayBackConnectionLost;

        public bool HasActiveDevice => _playBack.HasActiveDevice;

        public string ActiveDeviceName => _playBack.ActiveDeviceName;

        public string ActiveDeviceDetail => _playBack.ActiveDeviceDetail;

        public TrackViewModel? CurrentTrack => _playBack.CurrentTrack;

        public bool HasCurrentTrack => _playBack.HasCurrentTrack;

        public bool IsPlaying => _playBack.IsPlaying;

        public string PlayBackActionText => _playBack.PlayBackActionText;

        public bool IsShuffle => _playBack.IsShuffle;

        public bool IsRepeat => _playBack.IsRepeat;

        public bool IsSignedIn => _playBack.IsSignedIn;

        public bool CanSeek => _playBack.CanSeek;

        public bool CanTakeOver => _playBack.CanTakeOver;

        public bool IsPlayBackOwnedByThisDevice => _playBack.IsPlayBackOwnedByThisDevice;

        public bool IsPlayingOnAnotherDevice => _playBack.IsPlayingOnAnotherDevice;

        public double Volume
        {
            get => _playBack.Volume;
            set => _playBack.Volume = value;
        }

        public bool IsMuted => _playBack.IsMuted;

        public double VolumeLevel
        {
            get => _playBack.VolumeLevel;
            set => _playBack.VolumeLevel = value;
        }

        public double PositionSeconds => _playBack.PositionSeconds;

        public double DurationSeconds => _playBack.DurationSeconds;

        public string PositionText => _playBack.PositionText;

        public string DurationText => _playBack.DurationText;

        public double SeekPositionSeconds
        {
            get => _playBack.SeekPositionSeconds;
            set => _playBack.SeekPositionSeconds = value;
        }

        public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken) =>
            _playBack.SeekAsync(positionSeconds, cancellationToken);

        public void NotifyAccountChanged()
        {
            OnPropertyChanged(nameof(IsSignedIn));
            OnPropertyChanged(nameof(CanChoosePlayBackDevice));
            OnPropertyChanged(nameof(IsPlayBackConnectionLost));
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
            TakeOverPlayBackCommand.NotifyCanExecuteChanged();
        }
    }
}
