using System.Buffers;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.PlayBack
{
    // Speaks the SignalR JSON hub protocol over a plain WebSocket, because the SignalR client package is not
    // compatible with Native AOT. Only what the playback hub needs is implemented: RegisterDevice, Heartbeat,
    // UnregisterDevice and the DevicesChanged notification.
    public sealed class PlaybackHubPresence : IPlaybackPresence
    {
        const string HubPath = "playback/hub";

        const string HandshakeRequest = "{\"protocol\":\"json\",\"version\":1}";

        const byte RecordSeparator = 0x1e;

        const int InvocationMessageType = 1;

        const int CompletionMessageType = 3;

        const int CloseMessageType = 7;

        const int ReceiveBufferSizeBytes = 8192;

        static readonly TimeSpan _heartbeatInterval = TimeSpan.FromSeconds(15);

        static readonly TimeSpan _reconnectDelay = TimeSpan.FromSeconds(5);

        static readonly TimeSpan _invocationTimeout = TimeSpan.FromSeconds(10);

        static readonly TimeSpan _unregisterTimeout = TimeSpan.FromSeconds(2);

        readonly MusifyApiOptions _options;

        readonly IAuthenticationSession _authentication;

        readonly PlaybackDeviceIdentity _device;

        readonly TimeProvider _timeProvider;

        readonly ILogger<PlaybackHubPresence> _logger;

        readonly ConcurrentDictionary<string, TaskCompletionSource<string?>> _pendingInvocations =
            new ConcurrentDictionary<string, TaskCompletionSource<string?>>();

        int _lastInvocationId;

        public PlaybackHubPresence(
            MusifyApiOptions options,
            IAuthenticationSession authentication,
            PlaybackDeviceIdentity device,
            TimeProvider timeProvider,
            ILogger<PlaybackHubPresence> logger)
        {
            _options = options;
            _authentication = authentication;
            _device = device;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        public event Action? DevicesChanged;

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await RunConnectionAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception) when (IsConnectionFailure(exception))
                {
                    _logger.LogWarning(exception, "The playback presence connection ended and is retried.");
                }

                try
                {
                    await Task.Delay(_reconnectDelay, _timeProvider, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }

        static bool IsConnectionFailure(Exception exception) =>
            exception is WebSocketException
            || exception is HttpRequestException
            || exception is IOException
            || exception is InvalidDataException
            || exception is JsonException
            || exception is TimeoutException
            || exception is UnauthorizedAccessException
            || exception is InvalidOperationException;

        async Task RunConnectionAsync(CancellationToken cancellationToken)
        {
            var accessToken = await _authentication.GetAccessTokenAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(accessToken))
                throw new UnauthorizedAccessException("Sign in before registering the playback device.");

            using var socket = new ClientWebSocket();
            await socket.ConnectAsync(BuildHubUri(accessToken), cancellationToken);
            await SendAsync(socket, System.Text.Encoding.UTF8.GetBytes(HandshakeRequest), cancellationToken);

            // Not linked to the caller's token: cancelling it would abort the socket before the device is unregistered.
            using var connection = new CancellationTokenSource();
            var reader = ReadLoopAsync(socket, connection.Token);

            try
            {
                await InvokeAsync(socket, "RegisterDevice", WriteRegistration, cancellationToken);
                DevicesChanged?.Invoke();

                while (!cancellationToken.IsCancellationRequested)
                {
                    var completed = await Task.WhenAny(
                        reader,
                        Task.Delay(_heartbeatInterval, _timeProvider, cancellationToken));

                    if (completed == reader)
                    {
                        await reader;
                        throw new IOException("The playback hub closed the connection.");
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    await RefreshPresenceAsync(socket, cancellationToken);
                }
            }
            finally
            {
                await UnregisterAsync(socket, reader.IsCompleted);
                await connection.CancelAsync();

                try
                {
                    await reader;
                }
                catch (Exception exception) when (IsConnectionFailure(exception) || exception is OperationCanceledException)
                {
                    // The reader ends with the connection; the caller already handled the reason.
                }

                FailPendingInvocations(new IOException("The playback presence connection closed."));
            }
        }

        async Task RefreshPresenceAsync(ClientWebSocket socket, CancellationToken cancellationToken)
        {
            try
            {
                await InvokeAsync(socket, "Heartbeat", WriteDeviceId, cancellationToken);
            }
            catch (InvalidOperationException exception)
            {
                // The registration may have been cleaned up on the server; registering again is idempotent.
                _logger.LogInformation(exception, "The playback heartbeat was rejected; the device registers again.");
                await InvokeAsync(socket, "RegisterDevice", WriteRegistration, cancellationToken);
            }
        }

        async Task UnregisterAsync(ClientWebSocket socket, bool isReaderCompleted)
        {
            if (socket.State != WebSocketState.Open || isReaderCompleted)
                return;

            // Not tied to the caller's token: the device must still be unregistered while that token is cancelled.
            // The timeout bounds the wait.
            using var timeout = new CancellationTokenSource(_unregisterTimeout, _timeProvider);

            try
            {
                await InvokeAsync(socket, "UnregisterDevice", WriteDeviceId, timeout.Token);
            }
            catch (Exception exception) when (IsConnectionFailure(exception) || exception is OperationCanceledException)
            {
                // The device goes offline by itself when its heartbeat stops.
                _logger.LogDebug(exception, "The playback device could not be unregistered.");
            }
        }

        async Task InvokeAsync(
            ClientWebSocket socket,
            string target,
            Action<Utf8JsonWriter> writeArguments,
            CancellationToken cancellationToken)
        {
            var invocationId = Interlocked.Increment(ref _lastInvocationId).ToString(CultureInfo.InvariantCulture);
            var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pendingInvocations[invocationId] = completion;

            try
            {
                await SendAsync(socket, BuildInvocation(invocationId, target, writeArguments), cancellationToken);

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(_invocationTimeout);

                string? error;
                try
                {
                    error = await completion.Task.WaitAsync(timeout.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TimeoutException($"The playback hub did not answer {target}.");
                }

                if (error != null)
                    throw new InvalidOperationException($"The playback hub rejected {target}: {error}");
            }
            finally
            {
                _pendingInvocations.TryRemove(invocationId, out _);
            }
        }

        static byte[] BuildInvocation(string invocationId, string target, Action<Utf8JsonWriter> writeArguments)
        {
            var buffer = new ArrayBufferWriter<byte>();

            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                writer.WriteNumber("type", InvocationMessageType);
                writer.WriteString("invocationId", invocationId);
                writer.WriteString("target", target);
                writer.WriteStartArray("arguments");
                writeArguments(writer);
                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            return buffer.WrittenSpan.ToArray();
        }

        void WriteRegistration(Utf8JsonWriter writer)
        {
            var request = new RegisterPlaybackDeviceRequest(_device.Id, _device.Name, _device.Type);
            writer.WriteRawValue(
                JsonSerializer.SerializeToUtf8Bytes(request, PlaybackJsonContext.Default.RegisterPlaybackDeviceRequest));
        }

        void WriteDeviceId(Utf8JsonWriter writer) => writer.WriteStringValue(_device.Id);

        static async Task SendAsync(ClientWebSocket socket, byte[] payload, CancellationToken cancellationToken)
        {
            var message = new byte[payload.Length + 1];
            payload.CopyTo(message, 0);
            message[^1] = RecordSeparator;

            await socket.SendAsync(message, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
        }

        async Task ReadLoopAsync(ClientWebSocket socket, CancellationToken cancellationToken)
        {
            var buffer = new byte[ReceiveBufferSizeBytes];
            var pending = new List<byte>();

            while (!cancellationToken.IsCancellationRequested)
            {
                var result = await socket.ReceiveAsync(buffer, cancellationToken);

                if (result.MessageType == WebSocketMessageType.Close)
                    return;

                pending.AddRange(buffer.AsSpan(0, result.Count).ToArray());

                if (!ProcessRecords(pending))
                    return;
            }
        }

        // Returns false once the server asked to close the connection.
        bool ProcessRecords(List<byte> pending)
        {
            while (true)
            {
                var separatorIndex = pending.IndexOf(RecordSeparator);

                if (separatorIndex < 0)
                    return true;

                var record = pending.GetRange(0, separatorIndex).ToArray();
                pending.RemoveRange(0, separatorIndex + 1);

                if (!ProcessRecord(record))
                    return false;
            }
        }

        bool ProcessRecord(byte[] record)
        {
            using var document = JsonDocument.Parse(record);
            var root = document.RootElement;

            if (!root.TryGetProperty("type", out var typeElement))
            {
                // The handshake answer has no type; a refused handshake carries an error.
                if (root.TryGetProperty("error", out var handshakeError))
                    throw new InvalidDataException($"The playback hub refused the handshake: {handshakeError.GetString()}");

                return true;
            }

            switch (typeElement.GetInt32())
            {
                case CompletionMessageType:
                    CompleteInvocation(root);
                    return true;
                case InvocationMessageType:
                    if (root.TryGetProperty("target", out var target) && target.GetString() == "DevicesChanged")
                        DevicesChanged?.Invoke();

                    return true;
                case CloseMessageType:
                    return false;
                default:
                    return true;
            }
        }

        void CompleteInvocation(JsonElement completion)
        {
            if (!completion.TryGetProperty("invocationId", out var idElement))
                return;

            var invocationId = idElement.GetString();

            if (invocationId == null || !_pendingInvocations.TryGetValue(invocationId, out var pending))
                return;

            var error = completion.TryGetProperty("error", out var errorElement) ? errorElement.GetString() : null;
            pending.TrySetResult(error);
        }

        void FailPendingInvocations(Exception exception)
        {
            foreach (var pending in _pendingInvocations.Values)
                pending.TrySetException(exception);
        }

        Uri BuildHubUri(string accessToken)
        {
            var hub = new UriBuilder(new Uri(_options.BaseAddress, HubPath))
            {
                Scheme = _options.BaseAddress.Scheme == Uri.UriSchemeHttps ? "wss" : "ws",
                Query = "access_token=" + Uri.EscapeDataString(accessToken)
            };

            return hub.Uri;
        }
    }
}
