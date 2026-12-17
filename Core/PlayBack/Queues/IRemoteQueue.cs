using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;

namespace Musify.Native.Core.PlayBack.Queues
{
    public interface IRemoteQueue : IAsyncDisposable
    {
        Guid DeviceId { get; }

        bool IsRemoteSession { get; }

        PlayBackSnapshot? Snapshot { get; }

        bool OwnsPlayBack { get; }

        // True while the live connection to the playback hub is up. Without it, changes arrive only by polling.
        bool IsConnected { get; }

        event Action<PlayBackSnapshot>? SnapshotChanged;

        event Action<Exception>? Error;

        event Action? SessionReset;

        event Action? DevicesChanged;

        event Action? ConnectionChanged;

        Task<PlayBackSnapshot> RestoreAsync(CancellationToken cancellationToken);

        Task<PlayBackSnapshot> ReloadAsync(CancellationToken cancellationToken);

        Task<bool> ExecuteAsync(PlayBackOperation operation, CancellationToken cancellationToken);

        Task<bool> CheckpointAsync(
            Guid expectedEntryId,
            double positionSeconds,
            bool isPlaying,
            CancellationToken cancellationToken);

        Task<IReadOnlyList<PlayBackDevice>> GetDevicesAsync(CancellationToken cancellationToken);

        // Polls at the given interval while the hub is down and at a slower fallback rate while it is up.
        Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken);
    }
}
