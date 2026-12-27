using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.PlayBack.Queues;

namespace Musify.Native.VisualTests.Support
{
    sealed class DevicePreviewQueue : IRemoteQueue
    {
        readonly PlayBackDevice[] _devices = [
            new PlayBackDevice(Guid.NewGuid(), "Chrome on Windows", PlayBackDeviceType.Web, true),
            new PlayBackDevice(Guid.NewGuid(), "Studio PC", PlayBackDeviceType.Desktop, false),
            new PlayBackDevice(Guid.NewGuid(), "Pixel 8", PlayBackDeviceType.Mobile, false)
        ];

        public DevicePreviewQueue()
        {
            var track = new PlayBackTrack(Guid.NewGuid(), "Preview song", "Musify", VisualFixture.LayoutUserId, 180);
            var entry = new PlayBackQueueEntry(Guid.NewGuid(), track.Id, null, 0, PlayBackEntryOrigin.Track);
            Snapshot = new PlayBackSnapshot(1,
                new PlayBackState([entry], entry.Id, new TrackPlayBackContext(track.Id), Shuffle: false,
                    PlayBackRepeatMode.Off, DeviceId, null, 0, 0, IsPlaying: false), [track]);
        }

        public DevicePreviewQueue(PlayBackSnapshot snapshot)
        {
            Snapshot = snapshot with { State = snapshot.State with { ActiveDeviceId = DeviceId } };
        }

        public List<PlayBackOperation> Operations { get; } = [];

        public Guid DeviceId => _devices[0].Id;

        public PlayBackSnapshot Snapshot { get; private set; }

        public bool OwnsPlayBack => Snapshot.State.ActiveDeviceId == DeviceId;

        public bool IsConnected => true;

        public event Action? SnapshotChanged;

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

        public event Action? ConnectionChanged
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

        public Task<PlayBackSnapshot> RestoreAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Snapshot);

        public Task<PlayBackSnapshot> ReloadAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Snapshot);

        public Task<bool> ExecuteAsync(PlayBackOperation operation, CancellationToken cancellationToken)
        {
            Operations.Add(operation);

            // Accepted without reordering the preview.
            if (operation is MovePlayBackOperation)
                return Task.FromResult(true);

            if (operation is not TransferPlayBackOperation transfer || _devices.All(device => device.Id != transfer.TargetDeviceId))
                return Task.FromResult(false);

            Snapshot = Snapshot with
            {
                Version = Snapshot.Version + 1,
                State = Snapshot.State with { ActiveDeviceId = transfer.TargetDeviceId }
            };
            SnapshotChanged?.Invoke();
            return Task.FromResult(true);
        }

        public Task<bool> CheckpointAsync(Guid expectedEntryId, double positionSeconds, bool isPlaying,
            CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<IReadOnlyList<PlayBackDevice>> GetDevicesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlayBackDevice>>(_devices);

        public Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
