using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Models.Playback.Operations;

namespace Musify.Native.Core.Playback
{
    public interface IRemoteQueue : IAsyncDisposable
    {
        Guid DeviceId { get; }

        bool IsRemoteSession { get; }

        PlaybackSnapshot? Snapshot { get; }

        bool OwnsPlayback { get; }

        event Action<PlaybackSnapshot>? SnapshotChanged;

        event Action<Exception>? Error;

        event Action? SessionReset;

        event Action? DevicesChanged;

        Task<PlaybackSnapshot> RestoreAsync(CancellationToken cancellationToken);

        Task<PlaybackSnapshot> ReloadAsync(CancellationToken cancellationToken);

        Task<bool> ExecuteAsync(PlaybackOperation operation, CancellationToken cancellationToken);

        Task<bool> CheckpointAsync(
            Guid expectedEntryId,
            double positionSeconds,
            bool isPlaying,
            CancellationToken cancellationToken);

        Task<IReadOnlyList<PlaybackDevice>> GetDevicesAsync(CancellationToken cancellationToken);

        Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken);
    }
}
