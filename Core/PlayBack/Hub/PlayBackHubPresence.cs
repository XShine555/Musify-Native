using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.PlayBack.Hub
{
    // Registers this device on the playback hub, keeps it online with heartbeats and reports hub events.
    // Every failure is logged and retried: presence never ends before the caller cancels it.
    public sealed class PlayBackHubPresence : IPlayBackPresence
    {
        static readonly TimeSpan _heartbeatInterval = TimeSpan.FromSeconds(15);

        static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(5);

        static readonly TimeSpan _unregisterTimeout = TimeSpan.FromSeconds(2);

        readonly IPlayBackHubConnection _connection;

        readonly IAuthenticationSession _authentication;

        readonly PlayBackDeviceIdentity _device;

        readonly TimeProvider _timeProvider;

        readonly ILogger<PlayBackHubPresence> _logger;

        readonly Channel<PlayBackHubSignal> _signals = Channel.CreateUnbounded<PlayBackHubSignal>();

        volatile bool _isConnected;

        volatile bool _isStopping;

        public PlayBackHubPresence(
            IPlayBackHubConnection connection,
            IAuthenticationSession authentication,
            PlayBackDeviceIdentity device,
            TimeProvider timeProvider,
            ILogger<PlayBackHubPresence> logger)
        {
            _connection = connection;
            _authentication = authentication;
            _device = device;
            _timeProvider = timeProvider;
            _logger = logger;

            _connection.QueueSnapshotReceived += OnQueueSnapshotReceived;
            _connection.QueueChanged += OnQueueChanged;
            _connection.DevicesChanged += OnDevicesChanged;
            _connection.Reconnecting += OnReconnecting;
            _connection.Reconnected += OnReconnected;
            _connection.Closed += OnClosed;
            _authentication.CurrentUserChanged += OnCurrentUserChanged;
        }

        public bool IsConnected => _isConnected;

        public event Action? ConnectionChanged;

        public event Action? DevicesChanged;

        public event Action<PlayBackSnapshot>? QueueSnapshotReceived;

        public event Action<long>? QueueChanged;

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await RunSessionAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(
                        exception,
                        "The playback presence of device {DeviceId} failed and is retried.",
                        _device.Id);
                }

                try
                {
                    await Task.Delay(_retryDelay, _timeProvider, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }

        async Task RunSessionAsync(CancellationToken cancellationToken)
        {
            if (_authentication.CurrentUser == null)
            {
                _logger.LogDebug("The playback presence waits for a signed-in user.");

                return;
            }

            while (_signals.Reader.TryRead(out _))
            {
            }

            _isStopping = false;

            try
            {
                await _connection.StartAsync(cancellationToken);
                SetConnected(isConnected: true);
                await RegisterAsync(cancellationToken);

                while (true)
                {
                    var signal = await WaitForSignalAsync(cancellationToken);

                    if (signal == PlayBackHubSignal.Closed)
                        return;

                    if (signal == PlayBackHubSignal.Reconnected)
                        await RegisterAsync(cancellationToken);
                    else if (signal == PlayBackHubSignal.HeartbeatDue)
                        await RefreshPresenceAsync(cancellationToken);
                }
            }
            finally
            {
                await StopConnectionAsync();
            }
        }

        async Task<PlayBackHubSignal> WaitForSignalAsync(CancellationToken cancellationToken)
        {
            using var heartbeat = new CancellationTokenSource(_heartbeatInterval, _timeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, heartbeat.Token);

            try
            {
                return await _signals.Reader.ReadAsync(linked.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return PlayBackHubSignal.HeartbeatDue;
            }
        }

        async Task RegisterAsync(CancellationToken cancellationToken)
        {
            var request = new RegisterPlayBackDeviceRequest(_device.Id, _device.Name, _device.Type);

            try
            {
                await _connection.RegisterDeviceAsync(request, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // The queue works without the registry; the next heartbeat registers again.
                _logger.LogWarning(exception, "The playback device {DeviceId} could not be registered.", _device.Id);

                return;
            }

            DevicesChanged?.Invoke();
        }

        async Task RefreshPresenceAsync(CancellationToken cancellationToken)
        {
            if (!_isConnected)
                return;

            try
            {
                await _connection.HeartbeatAsync(_device.Id, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // The server may have dropped the registration; registering again is idempotent.
                _logger.LogInformation(
                    exception,
                    "The playback heartbeat of device {DeviceId} was rejected; the device registers again.",
                    _device.Id);

                await RegisterAsync(cancellationToken);
            }
        }

        async Task StopConnectionAsync()
        {
            var wasConnected = _isConnected;
            _isStopping = true;
            SetConnected(isConnected: false);

            if (wasConnected)
                await UnregisterAsync();

            await StopHubAsync();
        }

        async Task UnregisterAsync()
        {
            // Not tied to the caller's token: the device must still be unregistered while that token is cancelled.
            // The timeout bounds the wait.
            using var timeout = new CancellationTokenSource(_unregisterTimeout, _timeProvider);

            try
            {
                await _connection.UnregisterDeviceAsync(_device.Id, timeout.Token);
            }
            catch (Exception exception)
            {
                // The device goes offline by itself when its heartbeat stops.
                _logger.LogDebug(exception, "The playback device {DeviceId} could not be unregistered.", _device.Id);
            }
        }

        async Task StopHubAsync()
        {
            using var timeout = new CancellationTokenSource(_unregisterTimeout, _timeProvider);

            try
            {
                await _connection.StopAsync(timeout.Token);
            }
            catch (Exception exception)
            {
                _logger.LogDebug(exception, "The playback hub connection did not stop cleanly.");
            }
        }

        void SetConnected(bool isConnected)
        {
            if (_isConnected == isConnected)
                return;

            _isConnected = isConnected;
            ConnectionChanged?.Invoke();
        }

        void OnQueueSnapshotReceived(PlayBackSnapshot snapshot) => QueueSnapshotReceived?.Invoke(snapshot);

        void OnQueueChanged(long version) => QueueChanged?.Invoke(version);

        void OnDevicesChanged() => DevicesChanged?.Invoke();

        void OnReconnecting() => SetConnected(isConnected: false);

        void OnReconnected()
        {
            SetConnected(isConnected: true);
            _signals.Writer.TryWrite(PlayBackHubSignal.Reconnected);
        }

        void OnClosed(Exception? exception)
        {
            if (_isStopping)
                return;

            if (exception != null)
                _logger.LogWarning(exception, "The playback hub connection of device {DeviceId} closed.", _device.Id);

            SetConnected(isConnected: false);
            _signals.Writer.TryWrite(PlayBackHubSignal.Closed);
        }

        // A new user needs a new connection: the old one still carries the previous user's token.
        void OnCurrentUserChanged(object? sender, EventArgs eventArgs) =>
            _signals.Writer.TryWrite(PlayBackHubSignal.Closed);
    }
}
