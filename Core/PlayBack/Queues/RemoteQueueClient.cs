using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Http;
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
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            ArgumentNullException.ThrowIfNull(options);
            _httpClient.BaseAddress = options.BaseAddress;
            _authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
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
            ThrowIfDisposed();

            try
            {
                return await ReloadAsync(cancellationToken);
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
            ThrowIfDisposed();

            var (epoch, token) = CreateSessionToken(cancellationToken, out var linked);

            using (linked)
            {
                try
                {
                    using var request = await CreateRequestAsync(HttpMethod.Get, QueuePath, token);
                    using var response = await _httpClient.SendAsync(
                        request,
                        HttpCompletionOption.ResponseHeadersRead,
                        token);
                    await EnsureSuccessAsync(response, token);

                    var snapshot = await JsonSerializer.DeserializeAsync(
                        await response.Content.ReadAsStreamAsync(token),
                        PlayBackJsonContext.Default.PlayBackSnapshot,
                        token)
                        ?? throw new InvalidDataException("The playback queue response was empty.");

                    ValidateSnapshot(snapshot);
                    PublishSnapshot(snapshot, epoch);
                    token.ThrowIfCancellationRequested();

                    return GetSnapshotForEpoch(epoch) ?? throw new OperationCanceledException(token);
                }
                catch (OperationCanceledException exception) when (!token.IsCancellationRequested)
                {
                    throw new TimeoutException("The playback queue request timed out.", exception);
                }
            }
        }

        public async Task<bool> ExecuteAsync(PlayBackOperation operation, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(operation);
            ThrowIfDisposed();

            var (epoch, token) = CreateSessionToken(cancellationToken, out var linked);
            var entered = false;

            try
            {
                await _commands.WaitAsync(token);
                entered = true;

                var retriedConflict = false;
                while (true)
                {
                    token.ThrowIfCancellationRequested();

                    var current = GetSnapshotForEpoch(epoch);
                    var requestDto = new PlayBackCommandRequest(Guid.NewGuid(), current?.Version ?? 0, DeviceId, operation);
                    var endpoint = operation is CheckpointPlayBackOperation
                        ? $"{QueuePath}/checkpoint"
                        : $"{QueuePath}/commands";

                    using var response = await SendCommandWithRetryAsync(endpoint, requestDto, token);

                    if (response.StatusCode == HttpStatusCode.Conflict)
                    {
                        await ReloadAsync(token);
                        if (!IsCurrentEpoch(epoch))
                            return false;

                        if (!retriedConflict && IsSafeToRetry(operation))
                        {
                            retriedConflict = true;
                            continue;
                        }

                        return false;
                    }

                    await EnsureSuccessAsync(response, token);

                    if (response.StatusCode == HttpStatusCode.NoContent)
                    {
                        var snapshot = GetSnapshotForEpoch(epoch);
                        if (snapshot != null && snapshot.Version == requestDto.ExpectedVersion)
                        {
                            PublishSnapshot(snapshot with { Version = snapshot.Version + 1 }, epoch);
                        }
                        else
                        {
                            await ReloadAsync(token);
                        }

                        return true;
                    }

                    var updated = await JsonSerializer.DeserializeAsync(
                        await response.Content.ReadAsStreamAsync(token),
                        PlayBackJsonContext.Default.PlayBackSnapshot,
                        token)
                        ?? throw new InvalidDataException("The playback command response was empty.");

                    ValidateSnapshot(updated);
                    PublishSnapshot(updated, epoch);

                    return IsCurrentEpoch(epoch);
                }
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested)
                    PublishError(exception);

                throw;
            }
            finally
            {
                if (entered)
                    _commands.Release();

                linked.Dispose();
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
            ThrowIfDisposed();

            var (_, token) = CreateSessionToken(cancellationToken, out var linked);

            using (linked)
            {
                using var request = await CreateRequestAsync(HttpMethod.Get, DevicesPath, token);
                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
                await EnsureSuccessAsync(response, token);

                var devices = await JsonSerializer.DeserializeAsync(
                    await response.Content.ReadAsStreamAsync(token),
                    PlayBackJsonContext.Default.IReadOnlyListPlayBackDevice,
                    token)
                    ?? throw new InvalidDataException("The playback devices response was empty.");

                if (devices.Any(device => device == null || string.IsNullOrWhiteSpace(device.Name)))
                    throw new InvalidDataException("The playback devices response contained an invalid device.");

                return devices;
            }
        }

        public async Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            if (interval <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(interval), "Polling interval must be positive.");

            var presence = _presence.RunAsync(cancellationToken);

            try
            {
                await PollQueueAsync(interval, cancellationToken);
            }
            finally
            {
                try
                {
                    await presence;
                }
                catch (OperationCanceledException)
                {
                    // Presence stops together with polling.
                }
            }
        }

        async Task PollQueueAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            while (!linked.IsCancellationRequested)
            {
                try
                {
                    await _queueChanged.WaitAsync(GetPollingDelay(interval), linked.Token);
                }
                catch (OperationCanceledException) when (linked.IsCancellationRequested)
                {
                    break;
                }

                try
                {
                    await ReloadAsync(linked.Token);
                }
                catch (OperationCanceledException) when (linked.IsCancellationRequested)
                {
                    break;
                }
                catch (OperationCanceledException)
                {
                    // Cancelled without stopping the polling loop, for example by a request timeout; the next poll retries.
                }
                catch (UnauthorizedAccessException) when (_authentication.CurrentUser == null)
                {
                    // The user signed out while polling; there is no queue to reload.
                }
                catch (Exception exception)
                {
                    PublishError(exception);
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

        async Task<HttpRequestMessage> CreateRequestAsync(
            HttpMethod method,
            string path,
            CancellationToken cancellationToken)
        {
            var request = new HttpRequestMessage(method, path);

            try
            {
                var accessToken = await _authentication.GetAccessTokenAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(accessToken))
                    throw new UnauthorizedAccessException("Sign in before using the remote playback queue.");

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
            string endpoint,
            PlayBackCommandRequest command,
            CancellationToken cancellationToken)
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(command, PlayBackJsonContext.Default.PlayBackCommandRequest);

            for (var attempt = 0; ; attempt++)
            {
                using var request = await CreateRequestAsync(
                    HttpMethod.Post,
                    endpoint,
                    cancellationToken);
                request.Content = new ByteArrayContent(payload);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

                try
                {
                    return await _httpClient.SendAsync(
                        request,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken);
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

        static bool IsSafeToRetry(PlayBackOperation operation) =>
            operation is SetPlayingPlayBackOperation
            || operation is SeekPlayBackOperation
            || operation is SettingsPlayBackOperation;

        static Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (response.IsSuccessStatusCode)
                return Task.CompletedTask;

            throw new HttpRequestException(
                $"Playback queue request failed with HTTP {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        (long Epoch, CancellationToken Token) CreateSessionToken(
            CancellationToken callerToken,
            out CancellationTokenSource linked)
        {
            lock (_stateLock)
            {
                ThrowIfDisposed();

                linked = CancellationTokenSource.CreateLinkedTokenSource(
                    callerToken,
                    _lifetime.Token,
                    _sessionCancellation.Token);
                return (_sessionEpoch, linked.Token);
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

        // While the hub announces changes, polling only covers a missed announcement.
        TimeSpan GetPollingDelay(TimeSpan interval) =>
            _presence.IsConnected ? interval * ConnectedPollingMultiplier : interval;

        void OnPresenceDevicesChanged() => DevicesChanged?.Invoke();

        void OnPresenceConnectionChanged()
        {
            ConnectionChanged?.Invoke();

            // A lost connection may have missed announcements: the polling loop reloads now and then polls fast.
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
            catch (SemaphoreFullException)
            {
                // A wake-up is already pending, and it covers this one.
            }
            catch (ObjectDisposedException)
            {
                // The client is disposed; there is no polling left to wake.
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

        void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
