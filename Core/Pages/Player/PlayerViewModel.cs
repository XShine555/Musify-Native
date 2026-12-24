using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Audio;
using Musify.Native.Core.PlayBack.Devices;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.PlayBack.Remote;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Player
{
    public sealed class PlayerViewModel : ObservableObject
    {
        readonly PlayBackCoordinator _playBack;

        readonly NowPlaying _nowPlaying;

        readonly PlayBackQueue _queue;

        readonly RemotePlayBack _remote;

        readonly RemotePlayBackDevices _devices;

        readonly PlayBackDeviceDirectory _directory;

        readonly SessionState _session;

        readonly VolumeControl _volume;

        public PlayerViewModel(
            PlayBackCoordinator playBack,
            NowPlaying nowPlaying,
            PlayBackQueue queue,
            RemotePlayBack remote,
            RemotePlayBackDevices devices,
            PlayBackDeviceDirectory directory,
            SessionState session,
            VolumeControl volume)
        {
            _playBack = playBack;
            _nowPlaying = nowPlaying;
            _queue = queue;
            _remote = remote;
            _devices = devices;
            _directory = directory;
            _session = session;
            _volume = volume;

            PlayPauseCommand = new AsyncRelayCommand(
                _playBack.TogglePlayBackAsync,
                () => _nowPlaying.CurrentTrack != null);
            PreviousCommand = new AsyncRelayCommand(
                _playBack.PlayPreviousAsync,
                () => _queue.Tracks.Count > 0);
            NextCommand = new AsyncRelayCommand(
                _playBack.PlayNextAsync,
                () => _queue.Tracks.Count > 0);
            ToggleShuffleCommand = new AsyncRelayCommand(
                _remote.ToggleShuffleAsync,
                () => _session.IsSignedIn);
            ToggleRepeatCommand = new AsyncRelayCommand(
                _remote.ToggleRepeatAsync,
                () => _session.IsSignedIn);
            SeekCommand = new AsyncRelayCommand(
                cancellationToken => SeekAsync(SeekPositionSeconds, cancellationToken),
                () => _nowPlaying.CanSeek);
            TakeOverPlayBackCommand = new AsyncRelayCommand(
                _remote.TakeOverAsync,
                () => _remote.IsPlayingOnAnotherDevice);
            RefreshDevicesCommand = new RelayCommand(_devices.RequestRefresh);
            ToggleMuteCommand = new RelayCommand(_volume.ToggleMute);
            TransferPlayBackCommand = new AsyncRelayCommand<PlayBackDeviceViewModel>(
                (device, cancellationToken) => device == null
                    ? Task.CompletedTask
                    : _devices.TransferAsync(device.Id, cancellationToken));

            _nowPlaying.CommandsChanged += NotifyCommands;
            _nowPlaying.PropertyChanged += OnSourcePropertyChanged;
            _queue.PropertyChanged += OnSourcePropertyChanged;
            _remote.PropertyChanged += OnSourcePropertyChanged;
            _devices.PropertyChanged += OnSourcePropertyChanged;
            _directory.PropertyChanged += OnSourcePropertyChanged;
            _volume.PropertyChanged += OnSourcePropertyChanged;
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

        public ObservableCollection<PlayBackDeviceViewModel> OtherDevices => _directory.OtherDevices;

        public bool CanChoosePlayBackDevice => _devices.CanChoosePlayBackDevice;

        public bool HasOtherDevices => _directory.HasOtherDevices;

        public bool IsPlayBackConnectionLost => _devices.IsPlayBackConnectionLost;

        public bool HasActiveDevice => _directory.HasActiveDevice;

        public string ActiveDeviceName => _directory.ActiveDeviceName;

        public string ActiveDeviceDetail => _directory.ActiveDeviceDetail;

        public TrackViewModel? CurrentTrack => _nowPlaying.CurrentTrack;

        public bool HasCurrentTrack => _nowPlaying.HasCurrentTrack;

        public bool IsPlaying => _nowPlaying.IsPlaying;

        public string PlayBackActionText => _nowPlaying.PlayBackActionText;

        public bool IsShuffle => _queue.IsShuffle;

        public bool IsRepeat => _queue.IsRepeat;

        public bool IsSignedIn => _session.IsSignedIn;

        public bool CanSeek => _nowPlaying.CanSeek;

        public bool IsPlayBackOwnedByThisDevice => _playBack.IsPlayBackOwnedByThisDevice;

        public bool IsPlayingOnAnotherDevice => _remote.IsPlayingOnAnotherDevice;

        public double Volume
        {
            get => _volume.Volume;
            set => _volume.Volume = value;
        }

        public bool IsMuted => _volume.IsMuted;

        public double VolumeLevel
        {
            get => _volume.VolumeLevel;
            set => _volume.VolumeLevel = value;
        }

        public double PositionSeconds => _nowPlaying.PositionSeconds;

        public double DurationSeconds => _nowPlaying.DurationSeconds;

        public string PositionText => _nowPlaying.PositionText;

        public string DurationText => _nowPlaying.DurationText;

        public double SeekPositionSeconds
        {
            get => _nowPlaying.SeekPositionSeconds;
            set => _nowPlaying.SeekPositionSeconds = value;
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

        void OnSourcePropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) =>
            OnPropertyChanged(eventArgs.PropertyName);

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
