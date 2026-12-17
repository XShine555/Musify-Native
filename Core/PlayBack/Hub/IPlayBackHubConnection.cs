using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack.Hub
{
    public interface IPlayBackHubConnection : IAsyncDisposable
    {
        event Action<PlayBackSnapshot>? QueueSnapshotReceived;

        event Action<long>? QueueChanged;

        event Action? DevicesChanged;

        event Action? Reconnecting;

        event Action? Reconnected;

        event Action<Exception?>? Closed;

        Task StartAsync(CancellationToken cancellationToken);

        Task StopAsync(CancellationToken cancellationToken);

        Task RegisterDeviceAsync(RegisterPlayBackDeviceRequest request, CancellationToken cancellationToken);

        Task HeartbeatAsync(Guid deviceId, CancellationToken cancellationToken);

        Task UnregisterDeviceAsync(Guid deviceId, CancellationToken cancellationToken);
    }
}
