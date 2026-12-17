using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;

namespace Musify.Native.Core.PlayBack.Queues
{
    // Local playback without a signed-in remote session: this device always owns playback and no
    // remote snapshot exists. Callers branch on IsRemoteSession before using remote-only members.
    public sealed class LocalOnlyQueue : IRemoteQueue
    {
        public Guid DeviceId { get; } = Guid.NewGuid();

        public bool IsRemoteSession => false;

        public PlayBackSnapshot? Snapshot => null;

        public bool OwnsPlayBack => true;

        public bool IsConnected => true;

        public event Action<PlayBackSnapshot>? SnapshotChanged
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

        public event Action? ConnectionChanged
        {
            add
            {
            }
            remove
            {
            }
        }

        public Task<IReadOnlyList<PlayBackDevice>> GetDevicesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlayBackDevice>>([]);

        public Task<PlayBackSnapshot> RestoreAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Local playback has no remote queue to restore.");

        public Task<PlayBackSnapshot> ReloadAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Local playback has no remote queue to reload.");

        public Task<bool> ExecuteAsync(PlayBackOperation operation, CancellationToken cancellationToken) =>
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
