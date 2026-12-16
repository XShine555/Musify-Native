using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Models.Playback.Operations;

namespace Musify.Native.Core.Playback
{
    // Local playback without a signed-in remote session: this device always owns playback and no
    // remote snapshot exists. Callers branch on IsRemoteSession before using remote-only members.
    public sealed class LocalOnlyQueue : IRemoteQueue
    {
        public Guid DeviceId { get; } = Guid.NewGuid();

        public bool IsRemoteSession => false;

        public PlaybackSnapshot? Snapshot => null;

        public bool OwnsPlayback => true;

        public event Action<PlaybackSnapshot>? SnapshotChanged
        {
            add
            {
            }
            remove
            {
            }
        }

        public event Action<Exception>? Error
        {
            add
            {
            }
            remove
            {
            }
        }

        public event Action? SessionReset
        {
            add
            {
            }
            remove
            {
            }
        }

        public event Action? DevicesChanged
        {
            add
            {
            }
            remove
            {
            }
        }

        public Task<IReadOnlyList<PlaybackDevice>> GetDevicesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlaybackDevice>>([]);

        public Task<PlaybackSnapshot> RestoreAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Local playback has no remote queue to restore.");

        public Task<PlaybackSnapshot> ReloadAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Local playback has no remote queue to reload.");

        public Task<bool> ExecuteAsync(PlaybackOperation operation, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<bool> CheckpointAsync(
            Guid expectedEntryId,
            double positionSeconds,
            bool isPlaying,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
