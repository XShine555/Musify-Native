using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Playback;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Playback
{
    public sealed class PlaybackHubPresenceTests
    {
        static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task TheDeviceRegistersAndLearnsAboutDeviceChanges()
        {
            await using var hub = FakeHub.Start();
            var device = new PlaybackDeviceIdentity(Guid.NewGuid(), "Test desktop", PlaybackDeviceType.Desktop);
            var presence = CreatePresence(hub, device);
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            presence.DevicesChanged += () => changed.TrySetResult();
            using var cancellation = new CancellationTokenSource();

            var running = presence.RunAsync(cancellation.Token);
            await changed.Task.WaitAsync(_timeout, TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            await running.WaitAsync(_timeout, TestContext.Current.CancellationToken);

            var registration = hub.Invocations.First(invocation => invocation.Target == "RegisterDevice");
            using var arguments = JsonDocument.Parse(registration.Arguments);
            var request = arguments.RootElement[0];
            Assert.Equal(device.Id, request.GetProperty("deviceId").GetGuid());
            Assert.Equal("Test desktop", request.GetProperty("name").GetString());
            Assert.Equal("Desktop", request.GetProperty("type").GetString());
            Assert.Equal("test-token", hub.AccessToken);
        }

        [Fact]
        public async Task TheDeviceUnregistersWhenPresenceStops()
        {
            await using var hub = FakeHub.Start();
            var device = new PlaybackDeviceIdentity(Guid.NewGuid(), "Test desktop", PlaybackDeviceType.Desktop);
            var presence = CreatePresence(hub, device);
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            presence.DevicesChanged += () => changed.TrySetResult();
            using var cancellation = new CancellationTokenSource();

            var running = presence.RunAsync(cancellation.Token);
            await changed.Task.WaitAsync(_timeout, TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            await running.WaitAsync(_timeout, TestContext.Current.CancellationToken);

            var unregistration = hub.Invocations.Last();
            Assert.Equal("UnregisterDevice", unregistration.Target);
            using var arguments = JsonDocument.Parse(unregistration.Arguments);
            Assert.Equal(device.Id, arguments.RootElement[0].GetGuid());
        }

        [Fact]
        public async Task ADeviceChangeAnnouncedByTheHubIsReported()
        {
            await using var hub = FakeHub.Start();
            var presence = CreatePresence(
                hub,
                new PlaybackDeviceIdentity(Guid.NewGuid(), "Test desktop", PlaybackDeviceType.Desktop));
            var notifications = 0;
            var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            presence.DevicesChanged += () =>
            {
                if (Interlocked.Increment(ref notifications) == 2)
                    second.TrySetResult();
            };
            using var cancellation = new CancellationTokenSource();

            var running = presence.RunAsync(cancellation.Token);
            await hub.WaitForRegistrationAsync(_timeout);
            await hub.AnnounceDevicesChangedAsync(TestContext.Current.CancellationToken);
            await second.Task.WaitAsync(_timeout, TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            await running.WaitAsync(_timeout, TestContext.Current.CancellationToken);

            Assert.True(notifications >= 2);
        }

        static PlaybackHubPresence CreatePresence(FakeHub hub, PlaybackDeviceIdentity device) =>
            new PlaybackHubPresence(
                new MusifyApiOptions { BaseAddress = hub.BaseAddress },
                new TestAuthentication(new AuthenticatedUser("owner", "Owner")),
                device,
                TimeProvider.System,
                NullLogger<PlaybackHubPresence>.Instance);

        sealed record HubInvocation(string Target, string Arguments);

        sealed class FakeHub : IAsyncDisposable
        {
            const byte RecordSeparator = 0x1e;

            readonly HttpListener _listener = new HttpListener();

            readonly CancellationTokenSource _stop = new CancellationTokenSource();

            readonly TaskCompletionSource<WebSocket> _socket =
                new TaskCompletionSource<WebSocket>(TaskCreationOptions.RunContinuationsAsynchronously);

            readonly TaskCompletionSource _registered =
                new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            readonly ConcurrentQueue<HubInvocation> _invocations = new ConcurrentQueue<HubInvocation>();

            Task _serving = Task.CompletedTask;

            FakeHub(int port)
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}/");
                _listener.Prefixes.Add(BaseAddress.AbsoluteUri);
            }

            public Uri BaseAddress { get; }

            public string? AccessToken { get; private set; }

            public IReadOnlyList<HubInvocation> Invocations => _invocations.ToArray();

            public static FakeHub Start()
            {
                var probe = new TcpListener(IPAddress.Loopback, 0);
                probe.Start();
                var port = ((IPEndPoint)probe.LocalEndpoint).Port;
                probe.Stop();

                var hub = new FakeHub(port);
                hub._listener.Start();
                hub._serving = hub.ServeAsync();

                return hub;
            }

            public Task WaitForRegistrationAsync(TimeSpan timeout) => _registered.Task.WaitAsync(timeout);

            public async Task AnnounceDevicesChangedAsync(CancellationToken cancellationToken)
            {
                var socket = await _socket.Task.WaitAsync(_timeout, cancellationToken);
                await SendRecordAsync(socket, "{\"type\":1,\"target\":\"DevicesChanged\",\"arguments\":[]}", cancellationToken);
            }

            public async ValueTask DisposeAsync()
            {
                await _stop.CancelAsync();
                _listener.Close();

                try
                {
#pragma warning disable VSTHRD003 // reason: _serving is started by this fake hub and only awaited here to drain it
                    await _serving;
#pragma warning restore VSTHRD003
                }
                catch (Exception exception) when (exception is HttpListenerException
                    || exception is ObjectDisposedException
                    || exception is WebSocketException
                    || exception is OperationCanceledException)
                {
                    // The listener is closed on purpose.
                }

                _stop.Dispose();
            }

            async Task ServeAsync()
            {
                var context = await _listener.GetContextAsync();
                AccessToken = context.Request.QueryString["access_token"];

                var webSocketContext = await context.AcceptWebSocketAsync(subProtocol: null);
                var socket = webSocketContext.WebSocket;
                _socket.TrySetResult(socket);

                var buffer = new byte[4096];
                var pending = new List<byte>();

                while (socket.State == WebSocketState.Open)
                {
                    var result = await socket.ReceiveAsync(buffer, _stop.Token);

                    if (result.MessageType == WebSocketMessageType.Close)
                        return;

                    pending.AddRange(buffer.AsSpan(0, result.Count).ToArray());
                    await ProcessRecordsAsync(socket, pending);
                }
            }

            async Task ProcessRecordsAsync(WebSocket socket, List<byte> pending)
            {
                while (pending.IndexOf(RecordSeparator) is var index && index >= 0)
                {
                    var record = Encoding.UTF8.GetString(pending.GetRange(0, index).ToArray());
                    pending.RemoveRange(0, index + 1);
                    await HandleRecordAsync(socket, record);
                }
            }

            async Task HandleRecordAsync(WebSocket socket, string record)
            {
                using var document = JsonDocument.Parse(record);
                var root = document.RootElement;

                if (root.TryGetProperty("protocol", out _))
                {
                    await SendRecordAsync(socket, "{}", _stop.Token);
                    return;
                }

                var target = root.GetProperty("target").GetString() ?? string.Empty;
                _invocations.Enqueue(new HubInvocation(target, root.GetProperty("arguments").GetRawText()));
                var invocationId = root.GetProperty("invocationId").GetString();
                await SendRecordAsync(socket, $"{{\"type\":3,\"invocationId\":\"{invocationId}\"}}", _stop.Token);

                if (target == "RegisterDevice")
                {
                    _registered.TrySetResult();
                    await SendRecordAsync(socket, "{\"type\":1,\"target\":\"DevicesChanged\",\"arguments\":[]}", _stop.Token);
                }
            }

            static async Task SendRecordAsync(WebSocket socket, string json, CancellationToken cancellationToken)
            {
                var bytes = Encoding.UTF8.GetBytes(json + (char)RecordSeparator);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
            }
        }
    }
}
