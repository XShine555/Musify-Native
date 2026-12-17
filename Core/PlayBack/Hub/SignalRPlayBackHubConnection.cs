using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.PlayBack.Hub
{
    public sealed class SignalRPlayBackHubConnection : IPlayBackHubConnection
    {
        const string HubPath = "playback/hub";

        const string RegisterDeviceMethod = "RegisterDevice";

        const string HeartbeatMethod = "Heartbeat";

        const string UnregisterDeviceMethod = "UnregisterDevice";

        readonly HubConnection _connection;

        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        public SignalRPlayBackHubConnection(MusifyApiOptions options, IAccessTokenProvider accessTokens)
        {
            _connection = new HubConnectionBuilder()
                .WithUrl(new Uri(options.BaseAddress, HubPath), connection =>
                {
                    connection.AccessTokenProvider = () => accessTokens.GetAccessTokenAsync(_lifetime.Token).AsTask();
                })
                .WithAutomaticReconnect(new PlayBackHubRetryPolicy())
                .AddJsonProtocol(ConfigureJson)
                .Build();

            _connection.On<PlayBackSnapshot>("QueueSnapshot", snapshot => QueueSnapshotReceived?.Invoke(snapshot));
            _connection.On<long>("QueueChanged", version => QueueChanged?.Invoke(version));
            _connection.On("DevicesChanged", () => DevicesChanged?.Invoke());
            _connection.Reconnecting += OnReconnectingAsync;
            _connection.Reconnected += OnReconnectedAsync;
            _connection.Closed += OnClosedAsync;
        }

        public event Action<PlayBackSnapshot>? QueueSnapshotReceived;

        public event Action<long>? QueueChanged;

        public event Action? DevicesChanged;

        public event Action? Reconnecting;

        public event Action? Reconnected;

        public event Action<Exception?>? Closed;

        public Task StartAsync(CancellationToken cancellationToken) => _connection.StartAsync(cancellationToken);

        public Task StopAsync(CancellationToken cancellationToken) => _connection.StopAsync(cancellationToken);

        public Task RegisterDeviceAsync(RegisterPlayBackDeviceRequest request, CancellationToken cancellationToken) =>
            _connection.InvokeAsync(RegisterDeviceMethod, request, cancellationToken);

        public Task HeartbeatAsync(Guid deviceId, CancellationToken cancellationToken) =>
            _connection.InvokeAsync(HeartbeatMethod, deviceId, cancellationToken);

        public Task UnregisterDeviceAsync(Guid deviceId, CancellationToken cancellationToken) =>
            _connection.InvokeAsync(UnregisterDeviceMethod, deviceId, cancellationToken);

        public async ValueTask DisposeAsync()
        {
            await _lifetime.CancelAsync();
            await _connection.DisposeAsync();
            _lifetime.Dispose();
        }

        public static void ConfigureJson(JsonHubProtocolOptions options) =>
            options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, PlayBackJsonContext.Default);

        Task OnReconnectingAsync(Exception? exception)
        {
            Reconnecting?.Invoke();

            return Task.CompletedTask;
        }

        Task OnReconnectedAsync(string? connectionId)
        {
            Reconnected?.Invoke();

            return Task.CompletedTask;
        }

        Task OnClosedAsync(Exception? exception)
        {
            Closed?.Invoke(exception);

            return Task.CompletedTask;
        }
    }
}
