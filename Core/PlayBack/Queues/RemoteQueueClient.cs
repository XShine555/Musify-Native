using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class RemoteQueueClient : IRemoteQueue
    {
        const string QueuePath = "playback/queue";

        const string DevicesPath = "playback/devices";

        const int ConnectedPollingMultiplier = 6;

        readonly HttpClient _httpClient;

        readonly Uri _baseAddress;

        readonly IAuthenticationSession _authentication;

        readonly PlayBackDeviceIdentity _device;

        readonly IPlayBackPresence _presence;

        readonly ILogger<RemoteQueueClient> _logger;

        readonly SemaphoreSlim _commands = new SemaphoreSlim(1, 1);

        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        readonly Lock _stateLock = new Lock();

        readonly SemaphoreSlim _queueChanged = new SemaphoreSlim(0, 1);

        PlayBackSnapshot? _snapshot;

        CancellationTokenSource _sessionCancellation = new CancellationTokenSource();

        string? _sessionUserId;

        long _sessionEpoch;

        bool _disposed;

        public RemoteQueueClient(
            HttpClient httpClient,
            MusifyApiOptions options,
            IAuthenticationSession authentication,
            PlayBackDeviceIdentity device,
            IPlayBackPresence presence,
            ILogger<RemoteQueueClient> logger)
        {
            _httpClient = httpClient;
            _baseAddress = options.BaseAddress;
            _authentication = authentication;
            _logger = logger;
            _device = device;
            _presence = presence;
            _sessionUserId = authentication.CurrentUser?.Id;

            _authentication.CurrentUserChanged += OnCurrentUserChanged;
            _presence.DevicesChanged += OnPresenceDevicesChanged;
            _presence.ConnectionChanged += OnPresenceConnectionChanged;
            _presence.QueueSnapshotReceived += OnPresenceQueueSnapshotReceived;
            _presence.QueueChanged += OnPresenceQueueChanged;
        }

        public Guid DeviceId => _device.Id;

        public bool IsRemoteSession => true;

        public PlayBackSnapshot? Snapshot
        {
            get
            {
                lock (_stateLock)
                    return _snapshot;
            }
        }

        public bool OwnsPlayBack => Snapshot?.State.ActiveDeviceId == DeviceId;

        public event Action<PlayBackSnapshot>? SnapshotChanged;

        public event Action<Exception>? Error;

        public event Action? SessionReset;

        public bool IsConnected => _presence.IsConnected;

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
            using var session = BeginSessionRequest(cancellationToken);

            try
            {
                var snapshot = await GetAsync(
                    QueuePath,
                    PlayBackJsonContext.Default.PlayBackSnapshot,
                    session.Token).ConfigureAwait(false);

                ValidateSnapshot(snapshot);
                PublishSnapshot(snapshot, session.Epoch);
                session.Token.ThrowIfCancellationRequested();

                return GetSnapshotForEpoch(session.Epoch) ?? throw new OperationCanceledException(session.Token);
            }
            catch (OperationCanceledException exception) when (!session.Token.IsCancellationRequested)
            {
                throw new TimeoutException("The playback queue request timed out.", exception);
            }
        }

        public async Task<bool> ExecuteAsync(PlayBackOperation operation, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(operation);

            using var session = BeginSessionRequest(cancellationToken);
            var entered = false;

            try
            {
                await _commands.WaitAsync(session.Token).ConfigureAwait(false);
                entered = true;

                var previous = GetSnapshotForEpoch(session.Epoch);
                if (await TryExecuteOnceAsync(operation, session).ConfigureAwait(false))
                    return IsCurrentEpoch(session.Epoch);

                await ReloadAsync(session.Token).ConfigureAwait(false);

                return IsCurrentEpoch(session.Epoch)
                    && CanRetryAfterConflict(operation, previous, GetSnapshotForEpoch(session.Epoch))
                    && await RetryOnceAsync(operation, session).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
                when (session.Token.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception exception)
            {
                if (!session.Token.IsCancellationRequested)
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
            using var session = BeginSessionRequest(cancellationToken);
            var devices = await GetAsync(
                DevicesPath,
                PlayBackJsonContext.Default.IReadOnlyListPlayBackDevice,
                session.Token).ConfigureAwait(false);

            if (devices.Any(device => device == null || string.IsNullOrWhiteSpace(device.Name)))
                throw new InvalidDataException("The playback devices response contained an invalid device.");

            return devices;
        }

        public async Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            if (interval <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(interval), "Polling interval must be positive.");

            var presence = _presence.RunAsync(cancellationToken);

            try
            {
                await PollQueueAsync(interval, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                try
                {
                    await presence.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    _logger.LogDebug("The playback presence stopped with the queue polling.");
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            CancellationTokenSource sessionCancellation;
            lock (_stateLock)
            {
                if (_disposed)
                    return;

                _disposed = true;
                _authentication.CurrentUserChanged -= OnCurrentUserChanged;
                _presence.DevicesChanged -= OnPresenceDevicesChanged;
                _presence.ConnectionChanged -= OnPresenceConnectionChanged;
                _presence.QueueSnapshotReceived -= OnPresenceQueueSnapshotReceived;
                _presence.QueueChanged -= OnPresenceQueueChanged;
                sessionCancellation = _sessionCancellation;
            }

            await sessionCancellation.CancelAsync();
            sessionCancellation.Dispose();

            await _lifetime.CancelAsync();
            await _commands.WaitAsync();
            _commands.Release();
            _commands.Dispose();
            _queueChanged.Dispose();
            _lifetime.Dispose();
        }

        async Task PollQueueAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            var hasReportedFailure = false;

            while (!linked.IsCancellationRequested)
            {
                try
                {
                    await _queueChanged.WaitAsync(GetPollingDelay(interval), linked.Token).ConfigureAwait(false);
                    await ReloadAsync(linked.Token).ConfigureAwait(false);
                    hasReportedFailure = false;
                }
                catch (OperationCanceledException)
                {
                    _logger.LogDebug("A playback queue poll was cancelled.");
                }
                catch (SignInRequiredException) when (_authentication.CurrentUser == null)
                {
                    _logger.LogDebug("The playback queue poll waits for a signed-in user.");
                }
                catch (Exception exception) when (hasReportedFailure)
                {
                    _logger.LogDebug(exception, "The playback queue is still unreachable.");
                }
                catch (Exception exception)
                {
                    hasReportedFailure = true;
                    PublishError(exception);
                }
            }
        }

        async Task<bool> TryExecuteOnceAsync(PlayBackOperation operation, SessionRequest session)
        {
            session.Token.ThrowIfCancellationRequested();

            var command = new PlayBackCommandRequest(
                Guid.NewGuid(),
                GetSnapshotForEpoch(session.Epoch)?.Version ?? 0,
                DeviceId,
                operation);
            var path = operation is CheckpointPlayBackOperation ? $"{QueuePath}/checkpoint" : $"{QueuePath}/commands";
            using var response = await SendCommandWithRetryAsync(path, command, session.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Conflict)
                return false;

            EnsureSuccess(response);
            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                await AdvanceVersionAsync(command.ExpectedVersion, session).ConfigureAwait(false);
                return true;
            }

            var updated = await ReadAsync(
                response,
                PlayBackJsonContext.Default.PlayBackSnapshot,
                session.Token).ConfigureAwait(false);
            ValidateSnapshot(updated);
            PublishSnapshot(updated, session.Epoch);

            return true;
        }

        async Task<bool> RetryOnceAsync(PlayBackOperation operation, SessionRequest session)
        {
            if (await TryExecuteOnceAsync(operation, session).ConfigureAwait(false))
                return IsCurrentEpoch(session.Epoch);

            await ReloadAsync(session.Token).ConfigureAwait(false);

            return false;
        }

        async Task AdvanceVersionAsync(long expectedVersion, SessionRequest session)
        {
            var snapshot = GetSnapshotForEpoch(session.Epoch);
            if (snapshot != null && snapshot.Version == expectedVersion)
                PublishSnapshot(snapshot with { Version = snapshot.Version + 1 }, session.Epoch);
            else
                await ReloadAsync(session.Token).ConfigureAwait(false);
        }

        async Task<T> GetAsync<T>(string path, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(HttpMethod.Get, path, cancellationToken).ConfigureAwait(false);
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            EnsureSuccess(response);

            return await ReadAsync(response, typeInfo, cancellationToken).ConfigureAwait(false);
        }

        static async Task<T> ReadAsync<T>(
            HttpResponseMessage response,
            JsonTypeInfo<T> typeInfo,
            CancellationToken cancellationToken) =>
            await response.Content.ReadFromJsonAsync(typeInfo, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidDataException("The playback response was empty.");

        async Task<HttpRequestMessage> CreateRequestAsync(
            HttpMethod method,
            string path,
            CancellationToken cancellationToken)
        {
            var request = new HttpRequestMessage(method, new Uri(_baseAddress, path));

            try
            {
                var accessToken = await _authentication.GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(accessToken) && _authentication.IsOfflineSession)
                    throw new HttpRequestException("The playback queue is not reachable while offline.");

                if (string.IsNullOrWhiteSpace(accessToken))
                    throw new SignInRequiredException();

                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                return request;
            }
            catch
            {
                request.Dispose();
                throw;
            }
        }

        async Task<HttpResponseMessage> SendCommandWithRetryAsync(
            string path,
            PlayBackCommandRequest command,
            CancellationToken cancellationToken)
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(command, PlayBackJsonContext.Default.PlayBackCommandRequest);

            for (var attempt = 0; ; attempt++)
            {
                using var request = await CreateRequestAsync(HttpMethod.Post, path, cancellationToken)
                    .ConfigureAwait(false);
                request.Content = new ByteArrayContent(payload);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

                try
                {
                    return await _httpClient.SendAsync(
                        request,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (attempt == 0 && !cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning("A remote queue command timed out on the first attempt and is retried.");
                }
                catch (Exception exception)
                    when (attempt == 0
                        && !cancellationToken.IsCancellationRequested
                        && (exception is HttpRequestException || exception is IOException))
                {
                    _logger.LogWarning(
                        "A remote queue command failed on the first attempt with {ExceptionType} and is retried.",
                        exception.GetType().Name);
                }
            }
        }

        static bool CanRetryAfterConflict(
            PlayBackOperation operation,
            PlayBackSnapshot? previous,
            PlayBackSnapshot? current)
        {
            if (operation is SetPlayingPlayBackOperation
                || operation is SeekPlayBackOperation
                || operation is SettingsPlayBackOperation)
                return true;

            if (operation is CheckpointPlayBackOperation || operation is EndedPlayBackOperation)
                return false;

            return previous != null && current != null && DescribeControls(previous) == DescribeControls(current);
        }

        static string DescribeControls(PlayBackSnapshot snapshot) =>
            JsonSerializer.Serialize(
                snapshot.State with { PositionSeconds = 0, UpdatedAt = null },
                PlayBackJsonContext.Default.PlayBackState);

        static void EnsureSuccess(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new MusifyApiException(
                    response.StatusCode,
                    $"Playback queue request failed with HTTP {(int)response.StatusCode}.");
        }

        SessionRequest BeginSessionRequest(CancellationToken callerToken)
        {
            lock (_stateLock)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                return new SessionRequest(
                    _sessionEpoch,
                    CancellationTokenSource.CreateLinkedTokenSource(
                        callerToken,
                        _lifetime.Token,
                        _sessionCancellation.Token));
            }
        }

        PlayBackSnapshot? GetSnapshotForEpoch(long epoch)
        {
            lock (_stateLock)
                return _sessionEpoch == epoch ? _snapshot : null;
        }

        bool IsCurrentEpoch(long epoch)
        {
            lock (_stateLock)
                return !_disposed && _sessionEpoch == epoch;
        }

        void PublishSnapshot(PlayBackSnapshot snapshot, long epoch)
        {
            lock (_stateLock)
            {
                var current = _snapshot;

                if (_disposed
                    || epoch != _sessionEpoch
                    || (current != null && snapshot.Version <= current.Version))
                    return;

                _snapshot = snapshot;

                try
                {
                    SnapshotChanged?.Invoke(snapshot);
                }
                catch (Exception exception)
                {
                    PublishError(exception);
                }
            }
        }

        TimeSpan GetPollingDelay(TimeSpan interval) =>
            _presence.IsConnected ? interval * ConnectedPollingMultiplier : interval;

        void OnPresenceDevicesChanged() => DevicesChanged?.Invoke();

        void OnPresenceConnectionChanged()
        {
            ConnectionChanged?.Invoke();

            if (!_presence.IsConnected)
                WakePolling();
        }

        void OnPresenceQueueSnapshotReceived(PlayBackSnapshot snapshot)
        {
            try
            {
                ValidateSnapshot(snapshot);
            }
            catch (InvalidDataException exception)
            {
                PublishError(exception);

                return;
            }

            long epoch;

            lock (_stateLock)
                epoch = _sessionEpoch;

            PublishSnapshot(snapshot, epoch);
        }

        void OnPresenceQueueChanged(long version)
        {
            var current = Snapshot;

            if (current != null && version <= current.Version)
                return;

            WakePolling();
        }

        void WakePolling()
        {
            try
            {
                _queueChanged.Release();
            }
            catch (Exception exception)
                when (exception is SemaphoreFullException || exception is ObjectDisposedException)
            {
                _logger.LogDebug("The playback queue already has a pending reload or is closing.");
            }
        }

        void OnCurrentUserChanged(object? sender, EventArgs eventArgs)
        {
            var userId = _authentication.CurrentUser?.Id;

            lock (_stateLock)
            {
                if (_disposed || string.Equals(_sessionUserId, userId, StringComparison.Ordinal))
                    return;

                _sessionUserId = userId;
                _sessionEpoch++;
                _snapshot = null;
                _sessionCancellation.Cancel();
                _sessionCancellation.Dispose();
                _sessionCancellation = new CancellationTokenSource();

                try
                {
                    SessionReset?.Invoke();
                }
                catch (Exception exception)
                {
                    PublishError(exception);
                }
            }
        }

        static void ValidateSnapshot(PlayBackSnapshot snapshot)
        {
            if (snapshot.Version < 0
                || snapshot.State == null
                || snapshot.Tracks == null
                || snapshot.State.Items == null
                || snapshot.State.Items.Any(entry => entry == null)
                || snapshot.Tracks.Any(track => track == null))
                throw new InvalidDataException("The playback queue response did not contain a valid snapshot.");

            if (!double.IsFinite(snapshot.State.PositionSeconds)
                || snapshot.State.PositionSeconds < 0
                || snapshot.State.PositionRevision < 0)
                throw new InvalidDataException("The playback queue response contained an invalid playback position.");

            var currentEntryId = snapshot.State.CurrentEntryId;

            if (currentEntryId != null
                && !snapshot.State.Items.Any(entry => entry.Id == currentEntryId))
                throw new InvalidDataException(
                    "The playback queue response referenced a current entry that is not in the queue.");

            if (snapshot.State.Items.Select(entry => entry.Id).Distinct().Count() != snapshot.State.Items.Count)
                throw new InvalidDataException("The playback queue response contained duplicate entry IDs.");

            var trackIds = snapshot.Tracks.Select(track => track.Id).ToHashSet();

            if (snapshot.State.Items.Any(entry => !trackIds.Contains(entry.TrackId)))
                throw new InvalidDataException("The playback queue response omitted track details for a queue entry.");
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

        sealed class SessionRequest(long epoch, CancellationTokenSource cancellation) : IDisposable
        {
            public long Epoch => epoch;

            public CancellationToken Token { get; } = cancellation.Token;

            public void Dispose() => cancellation.Dispose();
        }
    }
}
