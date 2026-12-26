using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Settings;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.PlayBack.Queues;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class InMemoryRemoteQueue : IRemoteQueue
    {
        PlayBackSnapshot _snapshot = new PlayBackSnapshot(
            Version: 1,
            new PlayBackState(
                Items: [],
                CurrentEntryId: null,
                Context: null,
                Shuffle: false,
                PlayBackRepeatMode.Off,
                ActiveDeviceId: null,
                UpdatedAt: null,
                PositionSeconds: 0,
                PositionRevision: 0,
                IsPlaying: false),
            Tracks: []);

        public Func<PlayBackContext, IReadOnlyList<PlayBackTrack>> ResolveTracks { get; set; } = _ => [];

        public bool RejectsCheckpoints { get; set; }

        public Guid DeviceId { get; } = Guid.NewGuid();

        public PlayBackSnapshot? Snapshot => _snapshot;

        public bool OwnsPlayBack => _snapshot.State.ActiveDeviceId == DeviceId;

        public bool IsConnected => true;

        public event Action? SnapshotChanged;

        public event Action<Exception>? Error
        {
            add { }
            remove { }
        }

        public event Action? SessionReset
        {
            add { }
            remove { }
        }

        public event Action? DevicesChanged
        {
            add { }
            remove { }
        }

        public event Action? ConnectionChanged
        {
            add { }
            remove { }
        }

        public void MoveToDevice(Guid deviceId)
        {
            _snapshot = _snapshot with
            {
                Version = _snapshot.Version + 1,
                State = _snapshot.State with { ActiveDeviceId = deviceId }
            };
            SnapshotChanged?.Invoke();
        }

        public Task<PlayBackSnapshot> RestoreAsync(CancellationToken cancellationToken) => Task.FromResult(_snapshot);

        public Task<PlayBackSnapshot> ReloadAsync(CancellationToken cancellationToken) => Task.FromResult(_snapshot);

        public Task<bool> ExecuteAsync(PlayBackOperation operation, CancellationToken cancellationToken)
        {
            var changed = Apply(operation);
            if (changed == null)
                return Task.FromResult(false);

            _snapshot = changed with { Version = _snapshot.Version + 1 };
            SnapshotChanged?.Invoke();

            return Task.FromResult(true);
        }

        public Task<bool> CheckpointAsync(
            Guid expectedEntryId,
            double positionSeconds,
            bool isPlaying,
            CancellationToken cancellationToken) => RejectsCheckpoints
            ? Task.FromResult(false)
            : ExecuteAsync(new CheckpointPlayBackOperation(expectedEntryId, positionSeconds, isPlaying), cancellationToken);

        public Task<IReadOnlyList<PlayBackDevice>> GetDevicesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlayBackDevice>>([]);

        public Task StartPollingAsync(TimeSpan interval, CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        PlayBackSnapshot? Apply(PlayBackOperation operation)
        {
            var state = _snapshot.State;

            return operation switch
            {
                StartPlayBackOperation start => Start(start),
                TakeOverPlayBackOperation => WithState(state with { ActiveDeviceId = DeviceId, IsPlaying = false }),
                SelectPlayBackOperation select => Select(IndexOf(select.EntryId)),
                NextPlayBackOperation => Advance(),
                EndedPlayBackOperation => state.Repeat == PlayBackRepeatMode.Track ? Restart() : Advance(),
                PreviousPlayBackOperation => Select(Math.Max(0, IndexOf(state.CurrentEntryId) - 1)),
                SetPlayingPlayBackOperation playing => WithState(state with { IsPlaying = playing.IsPlaying }),
                CheckpointPlayBackOperation checkpoint => WithState(state with
                {
                    PositionSeconds = checkpoint.PositionSeconds,
                    IsPlaying = checkpoint.IsPlaying
                }),
                SeekPlayBackOperation seek => WithPosition(state with { PositionSeconds = seek.PositionSeconds }),
                SettingsPlayBackOperation settings => WithState(settings.Changes.Aggregate(state, ChangeSetting)),
                _ => null
            };
        }

        static PlayBackState ChangeSetting(PlayBackState state, PlayBackSetting setting) => setting switch
        {
            ShufflePlayBackSetting shuffle => state with { Shuffle = shuffle.Shuffle },
            RepeatPlayBackSetting repeat => state with { Repeat = repeat.Repeat },
            AutoplayPlayBackSetting autoplay => state with { IsAutoplayEnabled = autoplay.Autoplay },
            _ => state
        };

        PlayBackSnapshot? Start(StartPlayBackOperation operation)
        {
            var tracks = ResolveTracks(operation.Context);
            var items = tracks
                .Select((track, index) => new PlayBackQueueEntry(
                    Guid.NewGuid(),
                    track.Id,
                    SourceItemId: null,
                    index,
                    PlayBackEntryOrigin.Track))
                .ToArray();
            var selected = operation.Start is TrackPlayBackStart start
                ? items.FirstOrDefault(item => item.TrackId == start.TrackId)
                : items.FirstOrDefault();
            if (selected == null)
                return null;

            var state = _snapshot.State with
            {
                Items = items,
                CurrentEntryId = selected.Id,
                Context = operation.Context,
                Shuffle = operation.Shuffle,
                ActiveDeviceId = _snapshot.State.ActiveDeviceId ?? DeviceId,
                PositionSeconds = 0,
                IsPlaying = true
            };

            return WithPosition(state) with { Tracks = tracks };
        }

        PlayBackSnapshot? Advance()
        {
            var next = IndexOf(_snapshot.State.CurrentEntryId) + 1;

            return next < _snapshot.State.Items.Count
                ? Select(next)
                : WithPosition(_snapshot.State with { PositionSeconds = 0, IsPlaying = false });
        }

        PlayBackSnapshot Restart() => WithPosition(_snapshot.State with { PositionSeconds = 0 });

        PlayBackSnapshot? Select(int index) => index < 0 || index >= _snapshot.State.Items.Count
            ? null
            : WithPosition(_snapshot.State with
            {
                CurrentEntryId = _snapshot.State.Items[index].Id,
                PositionSeconds = 0,
                IsPlaying = true
            });

        PlayBackSnapshot WithPosition(PlayBackState state) =>
            WithState(state with { PositionRevision = state.PositionRevision + 1 });

        PlayBackSnapshot WithState(PlayBackState state) => _snapshot with { State = state };

        int IndexOf(Guid? entryId) =>
            _snapshot.State.Items.Select(item => (Guid?)item.Id).ToList().IndexOf(entryId);
    }
}
