using System.Net;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Endpoints;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class RemoteQueueClient : IRemoteQueue
    {
        readonly PlayBackApi _api;

        readonly SessionState _session;

        readonly PlayBackDeviceIdentity _device;

        readonly IPlayBackPresence _presence;

        readonly ILogger<RemoteQueueClient> _logger;

        readonly RemoteQueueState _state = new RemoteQueueState();

        readonly RemoteQueueReloadLoop _reloadLoop;

        readonly SemaphoreSlim _commands = new SemaphoreSlim(1, 1);

        int _disposeStarted;

        public RemoteQueueClient(
            PlayBackApi api,
            SessionState session,
            PlayBackDeviceIdentity device,
            IPlayBackPresence presence,
            TimeProvider timeProvider,
            ILogger<RemoteQueueClient> logger)
        {
            _api = api;
            _session = session;
            _device = device;
            _presence = presence;
            _logger = logger;
            _reloadLoop = new RemoteQueueReloadLoop(
                ReloadAsync,
                PublishError,
                presence,
                session,
                timeProvider,
                logger);

            _session.Changed += OnSessionChanged;
            _presence.DevicesChanged += OnPresenceDevicesChanged;
            _presence.ConnectionChanged += OnPresenceConnectionChanged;
            _presence.QueueSnapshotReceived += OnPresenceQueueSnapshotReceived;
            _presence.QueueChanged += OnPresenceQueueChanged;
        }

        public Guid DeviceId => _device.Id;

        public PlayBackSnapshot? Snapshot => _state.Snapshot;

        public bool OwnsPlayBack => Snapshot?.State.ActiveDeviceId == DeviceId;

        public bool IsConnected => _presence.IsConnected;

        public event Action? SnapshotChanged;

        public event Action<Exception>? Error;

        public event Action? SessionReset;

        public event Action? DevicesChanged;

        public event Action? ConnectionChanged;

        public async Task<PlayBackSnapshot> RestoreAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await ReloadAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                PublishError(exception);
                throw;
            }
        }

        public async Task<PlayBackSnapshot> ReloadAsync(CancellationToken cancellationToken)
        {
            using var request = _state.BeginRequest(cancellationToken);

            try
            {
                Publish(await _api.GetQueueAsync(request.Token).ConfigureAwait(false), request.Epoch);
                request.Token.ThrowIfCancellationRequested();

                return _state.GetSnapshot(request.Epoch) ?? throw new OperationCanceledException(request.Token);
            }
            catch (OperationCanceledException exception) when (!request.Token.IsCancellationRequested)
            {
                throw new TimeoutException("The playback queue request timed out.", exception);
            }
        }

        public async Task<bool> ExecuteAsync(PlayBackOperation operation, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(operation);

            using var request = _state.BeginRequest(cancellationToken);
            var entered = false;

            try
            {
                await _commands.WaitAsync(request.Token).ConfigureAwait(false);
                entered = true;

                return await ExecuteWithConflictRetryAsync(operation, request).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
                when (request.Token.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception exception)
            {
                if (!request.Token.IsCancellationRequested)
                    PublishError(exception);

                throw;
            }
            finally
            {
                if (entered)
                    _commands.Release();
            }
        }

        public Task<bool> CheckpointAsync(
            Guid expectedEntryId,
            double positionSeconds,
            bool isPlaying,
            CancellationToken cancellationToken) =>
            ExecuteAsync(new CheckpointPlayBackOperation(expectedEntryId, positionSeconds, isPlaying), cancellationToken);

        public async Task<IReadOnlyList<PlayBackDevice>> GetDevicesAsync(CancellationToken cancellationToken)
        {
            using var request = _state.BeginRequest(cancellationToken);

            return await _api.GetDevicesAsync(request.Token).ConfigureAwait(false);
        }

        public async Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            if (interval <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(interval), "Polling interval must be positive.");

            await _reloadLoop.RunAsync(interval, cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposeStarted, 1) == 1)
                return;

            _session.Changed -= OnSessionChanged;
            _presence.DevicesChanged -= OnPresenceDevicesChanged;
            _presence.ConnectionChanged -= OnPresenceConnectionChanged;
            _presence.QueueSnapshotReceived -= OnPresenceQueueSnapshotReceived;
            _presence.QueueChanged -= OnPresenceQueueChanged;

            _state.Dispose();
            _reloadLoop.Dispose();

            await _commands.WaitAsync();
            _commands.Release();
            _commands.Dispose();
        }

        async Task<bool> ExecuteWithConflictRetryAsync(PlayBackOperation operation, RemoteQueueRequest request)
        {
            var previous = _state.GetSnapshot(request.Epoch);
            if (await TryExecuteOnceAsync(operation, request).ConfigureAwait(false))
                return _state.IsCurrent(request.Epoch);

            await ReloadAsync(request.Token).ConfigureAwait(false);

            var current = _state.GetSnapshot(request.Epoch);
            if (!_state.IsCurrent(request.Epoch) || !ConflictedCommandPolicy.CanRetry(operation, previous, current))
                return false;

            if (await TryExecuteOnceAsync(operation, request).ConfigureAwait(false))
                return _state.IsCurrent(request.Epoch);

            await ReloadAsync(request.Token).ConfigureAwait(false);

            return false;
        }

        async Task<bool> TryExecuteOnceAsync(PlayBackOperation operation, RemoteQueueRequest request)
        {
            request.Token.ThrowIfCancellationRequested();

            var command = new PlayBackCommandRequest(
                Guid.NewGuid(),
                _state.GetSnapshot(request.Epoch)?.Version ?? 0,
                DeviceId,
                operation);

            try
            {
                if (operation is CheckpointPlayBackOperation)
                    await SaveCheckpointAsync(command, request).ConfigureAwait(false);
                else
                    Publish(await _api.ExecuteAsync(command, request.Token).ConfigureAwait(false), request.Epoch);

                return true;
            }
            catch (MusifyApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
            {
                return false;
            }
        }

        async Task SaveCheckpointAsync(PlayBackCommandRequest command, RemoteQueueRequest request)
        {
            await _api.SaveCheckpointAsync(command, request.Token).ConfigureAwait(false);

            var snapshot = _state.GetSnapshot(request.Epoch);
            if (snapshot != null && snapshot.Version == command.ExpectedVersion)
                Publish(snapshot with { Version = snapshot.Version + 1 }, request.Epoch);
            else
                await ReloadAsync(request.Token).ConfigureAwait(false);
        }

        void Publish(PlayBackSnapshot snapshot, long epoch)
        {
            PlayBackSnapshotValidator.Validate(snapshot);

            if (_state.TryAdvance(snapshot, epoch))
                Raise(SnapshotChanged);
        }

        void OnPresenceDevicesChanged() => DevicesChanged?.Invoke();

        void OnPresenceConnectionChanged()
        {
            ConnectionChanged?.Invoke();

            if (!_presence.IsConnected)
                _reloadLoop.RequestReload();
        }

        void OnPresenceQueueSnapshotReceived(PlayBackSnapshot snapshot)
        {
            try
            {
                Publish(snapshot, _state.Epoch);
            }
            catch (InvalidDataException exception)
            {
                PublishError(exception);
            }
        }

        void OnPresenceQueueChanged(long version)
        {
            var current = Snapshot;
            if (current == null || version > current.Version)
                _reloadLoop.RequestReload();
        }

        void OnSessionChanged(SessionChange change)
        {
            if (!change.IdentityChanged)
                return;

            _state.StartNewEpoch();
            Raise(SessionReset);
        }

        void Raise(Action? listeners)
        {
            try
            {
                listeners?.Invoke();
            }
            catch (Exception exception)
            {
                PublishError(exception);
            }
        }

        void PublishError(Exception exception)
        {
            _logger.LogWarning(exception, "Remote playback queue error.");

            try
            {
                Error?.Invoke(exception);
            }
            catch (Exception listenerException)
            {
                _logger.LogError(listenerException, "A remote playback queue error listener failed.");
            }
        }
    }
}
