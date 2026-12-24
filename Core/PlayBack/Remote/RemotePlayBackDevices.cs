using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.PlayBack.Devices;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.PlayBack.Remote
{
    public sealed class RemotePlayBackDevices : ObservableObject, IDisposable
    {
        readonly RemotePlayBack _remote;

        readonly IRemoteQueue _remoteQueue;

        readonly PlayBackDeviceDirectory _directory;

        readonly SessionState _session;

        readonly IUiDispatcher _uiDispatcher;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        readonly ILoadingScope _loading;

        public RemotePlayBackDevices(
            RemotePlayBack remote,
            IRemoteQueue remoteQueue,
            PlayBackDeviceDirectory directory,
            SessionState session,
            IUiDispatcher uiDispatcher,
            BackgroundWork background,
            IErrorReporter errors,
            ILoadingScope loading)
        {
            _remote = remote;
            _remoteQueue = remoteQueue;
            _directory = directory;
            _session = session;
            _uiDispatcher = uiDispatcher;
            _background = background;
            _errors = errors;
            _loading = loading;

            _remote.PropertyChanged += OnRemotePropertyChanged;
            _remoteQueue.DevicesChanged += OnDevicesChanged;
            _remoteQueue.ConnectionChanged += OnConnectionChanged;
        }

        public bool CanChoosePlayBackDevice => _session.IsSignedIn;

        public bool IsPlayBackConnectionLost => CanChoosePlayBackDevice && !_remoteQueue.IsConnected;

        public void RequestRefresh() => _background.Run(RefreshAsync, "Refresh playback devices");

        public async Task RefreshAsync(CancellationToken cancellationToken)
        {
            if (!CanChoosePlayBackDevice)
            {
                _uiDispatcher.Post(() =>
                {
                    _directory.Reset();
                    NotifyConnectionChanged();
                });
                return;
            }

            var generation = _session.Generation;
            var devices = await _remoteQueue.GetDevicesAsync(cancellationToken);

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation && _session.IsSignedIn)
                    ShowDevices(devices);
            });
        }

        public async Task TransferAsync(Guid deviceId, CancellationToken cancellationToken)
        {
            if (!_session.IsSignedIn)
                return;

            if (deviceId == _remoteQueue.DeviceId)
            {
                if (!_remoteQueue.OwnsPlayBack)
                    await _remote.TakeOverAsync(cancellationToken);

                return;
            }

            var state = _remoteQueue.Snapshot?.State;
            if (state == null || !state.CurrentEntryId.HasValue)
            {
                _errors.Report(new UserMessageException(UiText.NothingToTransfer));
                return;
            }

            if (state.ActiveDeviceId == deviceId)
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
                    _remote.ApplySnapshot(updated);
            }, cancellationToken);
        }

        public void Dispose()
        {
            _remote.PropertyChanged -= OnRemotePropertyChanged;
            _remoteQueue.DevicesChanged -= OnDevicesChanged;
            _remoteQueue.ConnectionChanged -= OnConnectionChanged;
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

        void OnRemotePropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) => NotifyConnectionChanged();

        void OnConnectionChanged() =>
            _uiDispatcher.Post(() =>
            {
                OnPropertyChanged(nameof(IsPlayBackConnectionLost));

                if (!_remoteQueue.IsConnected)
                    return;

                _errors.Clear();
                RequestRefresh();
            });

        void OnDevicesChanged()
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation && _session.IsSignedIn)
                    RequestRefresh();
            });
        }

        void ShowDevices(IReadOnlyList<PlayBackDevice> devices)
        {
            _directory.ShowDevices(devices, _remoteQueue.Snapshot?.State.ActiveDeviceId);
            NotifyConnectionChanged();
        }

        void NotifyConnectionChanged()
        {
            OnPropertyChanged(nameof(CanChoosePlayBackDevice));
            OnPropertyChanged(nameof(IsPlayBackConnectionLost));
        }
    }
}
