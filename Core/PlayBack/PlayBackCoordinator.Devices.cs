using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlayBackCoordinator
    {
        IReadOnlyList<PlayBackDevice> _devices = [];

        string _activeDeviceName = UiText.NoActiveDevice;

        string _activeDeviceDetail = string.Empty;

        bool _hasActiveDevice;

        public BatchedObservableCollection<PlayBackDeviceViewModel> OtherDevices { get; } = [];

        public bool CanChoosePlayBackDevice => IsSignedIn && _remoteQueue.IsRemoteSession;

        public bool HasOtherDevices => OtherDevices.Count > 0;

        public bool IsPlayBackConnectionLost => CanChoosePlayBackDevice && !_remoteQueue.IsConnected;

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

        public Task PrepareAudioAsync(CancellationToken cancellationToken) => _playBack.PrepareAsync(cancellationToken);

        public void RequestDevicesRefresh() =>
            _background.Run(RefreshDevicesAsync, "Refresh playback devices");

        public async Task RefreshDevicesAsync(CancellationToken cancellationToken)
        {
            if (!CanChoosePlayBackDevice)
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

        public async Task TransferPlayBackAsync(Guid deviceId, CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            if (deviceId == _remoteQueue.DeviceId)
            {
                if (!_remoteQueue.OwnsPlayBack)
                    await TakeOverPlayBackAsync(cancellationToken);

                return;
            }

            var snapshot = _remoteQueue.Snapshot;

            if (snapshot == null || snapshot.State.CurrentEntryId == null)
            {
                _errors.Report(new UserMessageException(UiText.NothingToTransfer));

                return;
            }

            if (snapshot.State.ActiveDeviceId == deviceId)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await _remoteQueue.ExecuteAsync(new TransferPlayBackOperation(deviceId), token))
                {
                    await ReportFailedTransferAsync(deviceId, token);
                    return;
                }

                var updated = _remoteQueue.Snapshot;

                if (updated != null)
                    ApplyRemoteSnapshot(updated);
            }, cancellationToken);
        }

        async Task ReportFailedTransferAsync(Guid deviceId, CancellationToken cancellationToken)
        {
            var devices = await _remoteQueue.GetDevicesAsync(cancellationToken);
            ApplyDevices(devices);

            var message = devices.Any(device => device.Id == deviceId)
                ? UiText.RemoteQueueChanged
                : UiText.PlayBackDeviceUnavailable;

            _errors.Report(new UserMessageException(message));
        }

        void OnRemoteConnectionChanged() =>
            _uiDispatcher.Post(() =>
            {
                OnPropertyChanged(nameof(IsPlayBackConnectionLost));

                if (!_remoteQueue.IsConnected)
                    return;

                _errors.Clear();
                RequestDevicesRefresh();
            });

        void OnRemoteDevicesChanged()
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation && IsSignedIn)
                    RequestDevicesRefresh();
            });
        }

        void ApplyDevices(IReadOnlyList<PlayBackDevice> devices)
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

            var otherDevices = _devices
                .Where(device => device.Id != activeDeviceId)
                .Select(device => new PlayBackDeviceViewModel(
                    device.Id,
                    DescribeDeviceName(device),
                    DescribeDeviceDetail(device),
                    device.Type))
                .ToArray();
            if (!OtherDevices.SequenceEqual(otherDevices))
                OtherDevices.ReplaceAll(otherDevices);

            OnPropertyChanged(nameof(HasOtherDevices));
            OnPropertyChanged(nameof(CanChoosePlayBackDevice));
            OnPropertyChanged(nameof(IsPlayBackConnectionLost));
        }

        string DescribeDeviceName(PlayBackDevice device) =>
            device.Id == _remoteQueue.DeviceId ? UiText.ThisDevice : device.Name;

        string DescribeDeviceDetail(PlayBackDevice device) =>
            device.Id == _remoteQueue.DeviceId ? device.Name : DescribeDeviceType(device.Type);

        static string DescribeDeviceType(PlayBackDeviceType type) => type switch
        {
            PlayBackDeviceType.Web => UiText.WebPlayer,
            PlayBackDeviceType.Desktop => UiText.DesktopApp,
            PlayBackDeviceType.Mobile => UiText.MobileApp,
            _ => string.Empty
        };
    }
}
