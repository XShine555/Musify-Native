using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlayBackCoordinator
    {
        public bool CanChoosePlayBackDevice => IsSignedIn && _remoteQueue.IsRemoteSession;

        public bool IsPlayBackConnectionLost => CanChoosePlayBackDevice && !_remoteQueue.IsConnected;

        public Task PrepareAudioAsync(CancellationToken cancellationToken) => _playBack.PrepareAsync(cancellationToken);

        public void RequestDevicesRefresh() =>
            _background.Run(RefreshDevicesAsync, "Refresh playback devices");

        public async Task RefreshDevicesAsync(CancellationToken cancellationToken)
        {
            if (!CanChoosePlayBackDevice)
            {
                _uiDispatcher.Post(() =>
                {
                    Devices.Reset();
                    NotifyConnectionChanged();
                });
                return;
            }

            var generation = _session.Generation;
            var devices = await _remoteQueue.GetDevicesAsync(cancellationToken);

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation && IsSignedIn)
                    ShowDevices(devices);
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
            ShowDevices(devices);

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

        void ShowDevices(IReadOnlyList<PlayBackDevice> devices)
        {
            Devices.ShowDevices(devices, ActiveDeviceId);
            NotifyConnectionChanged();
        }

        void NotifyConnectionChanged()
        {
            OnPropertyChanged(nameof(CanChoosePlayBackDevice));
            OnPropertyChanged(nameof(IsPlayBackConnectionLost));
        }
    }
}
