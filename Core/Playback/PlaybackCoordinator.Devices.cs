using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Models.Playback.Operations;
using Musify.Native.Core.Pages.Player;

namespace Musify.Native.Core.Playback
{
    public sealed partial class PlaybackCoordinator
    {
        IReadOnlyList<PlaybackDevice> _devices = [];

        string _activeDeviceName = UiText.NoActiveDevice;

        string _activeDeviceDetail = string.Empty;

        bool _hasActiveDevice;

        public ObservableCollection<PlaybackDeviceViewModel> OtherDevices { get; } = [];

        public bool CanChoosePlaybackDevice => IsSignedIn && _remoteQueue.IsRemoteSession;

        public bool HasOtherDevices => OtherDevices.Count > 0;

        public bool HasActiveDevice
        {
            get => _hasActiveDevice;
            private set => SetProperty(ref _hasActiveDevice, value);
        }

        public string ActiveDeviceName
        {
            get => _activeDeviceName;
            private set => SetProperty(ref _activeDeviceName, value);
        }

        public string ActiveDeviceDetail
        {
            get => _activeDeviceDetail;
            private set => SetProperty(ref _activeDeviceDetail, value);
        }

        public Task PrepareAudioAsync(CancellationToken cancellationToken) => _playback.PrepareAsync(cancellationToken);

        public void RequestDevicesRefresh() =>
            _background.Run(RefreshDevicesAsync, "Refresh playback devices");

        public async Task RefreshDevicesAsync(CancellationToken cancellationToken)
        {
            if (!CanChoosePlaybackDevice)
            {
                _uiDispatcher.Post(() => ApplyDevices([]));
                return;
            }

            var generation = _session.Generation;
            var devices = await _remoteQueue.GetDevicesAsync(cancellationToken);

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation && IsSignedIn)
                    ApplyDevices(devices);
            });
        }

        public async Task TransferPlaybackAsync(Guid deviceId, CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            if (deviceId == _remoteQueue.DeviceId)
            {
                if (!_remoteQueue.OwnsPlayback)
                    await TakeOverPlaybackAsync(cancellationToken);

                return;
            }

            var snapshot = _remoteQueue.Snapshot;

            if (snapshot == null || snapshot.State.CurrentEntryId == null || snapshot.State.ActiveDeviceId == deviceId)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new TransferPlaybackOperation(deviceId), token))
                    return;

                var updated = _remoteQueue.Snapshot;

                if (updated != null)
                    ApplyRemoteSnapshot(updated);
            }, cancellationToken);
        }

        void OnRemoteDevicesChanged()
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation && IsSignedIn)
                    RequestDevicesRefresh();
            });
        }

        void ApplyDevices(IReadOnlyList<PlaybackDevice> devices)
        {
            _devices = devices;
            RebuildDeviceList();
        }

        void RebuildDeviceList()
        {
            var activeDeviceId = _remoteQueue.Snapshot?.State.ActiveDeviceId;
            var activeDevice = _devices.FirstOrDefault(device => device.Id == activeDeviceId);

            HasActiveDevice = activeDevice != null;
            ActiveDeviceName = activeDevice != null ? DescribeDeviceName(activeDevice) : UiText.NoActiveDevice;
            ActiveDeviceDetail = activeDevice != null ? DescribeDeviceDetail(activeDevice) : string.Empty;

            OtherDevices.Clear();

            foreach (var device in _devices.Where(device => device.Id != activeDeviceId))
                OtherDevices.Add(new PlaybackDeviceViewModel(
                    device.Id, DescribeDeviceName(device), DescribeDeviceDetail(device), device.Type));

            OnPropertyChanged(nameof(HasOtherDevices));
            OnPropertyChanged(nameof(CanChoosePlaybackDevice));
        }

        string DescribeDeviceName(PlaybackDevice device) =>
            device.Id == _remoteQueue.DeviceId ? UiText.ThisDevice : device.Name;

        string DescribeDeviceDetail(PlaybackDevice device) =>
            device.Id == _remoteQueue.DeviceId ? device.Name : DescribeDeviceType(device.Type);

        static string DescribeDeviceType(PlaybackDeviceType type) => type switch
        {
            PlaybackDeviceType.Web => UiText.WebPlayer,
            PlaybackDeviceType.Desktop => UiText.DesktopApp,
            PlaybackDeviceType.Mobile => UiText.MobileApp,
            _ => string.Empty
        };
    }
}
