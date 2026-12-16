using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Models.Playback.Contexts;
using Musify.Native.Core.Models.Playback.Operations;
using Musify.Native.Core.Playback;

namespace Musify.Native.VisualTests.Support
{
    sealed class DevicePreviewQueue : IRemoteQueue
    {
        readonly PlaybackDevice[] _devices = [
            new PlaybackDevice(Guid.NewGuid(), "Chrome on Windows", PlaybackDeviceType.Web, true),
            new PlaybackDevice(Guid.NewGuid(), "Studio PC", PlaybackDeviceType.Desktop, false),
            new PlaybackDevice(Guid.NewGuid(), "Pixel 8", PlaybackDeviceType.Mobile, false)
        ];

        public DevicePreviewQueue()
        {
            var track = new PlaybackTrack(Guid.NewGuid(), "Preview song", "Musify", VisualFixture.LayoutUserId, 180);
            var entry = new PlaybackQueueEntry(Guid.NewGuid(), track.Id, null, 0, PlaybackEntryOrigin.Track);
            Snapshot = new PlaybackSnapshot(1,
                new PlaybackState([entry], entry.Id, new TrackPlaybackContext(track.Id), Shuffle: false,
                    PlaybackRepeatMode.Off, DeviceId, null, 0, 0, IsPlaying: false), [track]);
        }

        public Guid DeviceId => _devices[0].Id;

        public bool IsRemoteSession => true;

        public PlaybackSnapshot Snapshot { get; private set; }

        public bool OwnsPlayback => Snapshot.State.ActiveDeviceId == DeviceId;

        public event Action<PlaybackSnapshot>? SnapshotChanged;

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

        public Task<PlaybackSnapshot> RestoreAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Snapshot);

        public Task<PlaybackSnapshot> ReloadAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Snapshot);

        public Task<bool> ExecuteAsync(PlaybackOperation operation, CancellationToken cancellationToken)
        {
            if (operation is not TransferPlaybackOperation transfer || _devices.All(device => device.Id != transfer.TargetDeviceId))
                return Task.FromResult(false);

            Snapshot = Snapshot with
            {
                Version = Snapshot.Version + 1,
                State = Snapshot.State with { ActiveDeviceId = transfer.TargetDeviceId }
            };
            SnapshotChanged?.Invoke(Snapshot);
            return Task.FromResult(true);
        }

        public Task<bool> CheckpointAsync(Guid expectedEntryId, double positionSeconds, bool isPlaying,
            CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<IReadOnlyList<PlaybackDevice>> GetDevicesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlaybackDevice>>(_devices);

        public Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
