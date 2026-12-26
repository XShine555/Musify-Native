using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Settings;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.PlayBack.Queues;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack.Queues
{
    public sealed class ConflictedCommandPolicyTests
    {
        static readonly PlayBackContext _context = new TrackPlayBackContext(TrackId(1));

        static readonly PlayBackSnapshot _previous = Create(
            version: 1,
            entries: [1, 2],
            current: 1,
            activeDevice: null,
            isPlaying: true,
            positionSeconds: 10,
            positionRevision: 0,
            shuffle: false,
            repeat: PlayBackRepeatMode.Off);

        static readonly PlayBackSnapshot _onlyPositionChanged = _previous with
        {
            Version = 2,
            State = _previous.State with { PositionSeconds = 25, UpdatedAt = DateTime.UnixEpoch }
        };

        static readonly PlayBackSnapshot _entryChanged = _previous with
        {
            Version = 2,
            State = _previous.State with { CurrentEntryId = EntryId(2) }
        };

        public static TheoryData<PlayBackOperation> AbsoluteOperations =>
        [
            new SetPlayingPlayBackOperation(EntryId(1), IsPlaying: true),
            new SeekPlayBackOperation(EntryId(1), PositionSeconds: 30),
            new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)])
        ];

        public static TheoryData<PlayBackOperation> EngineReports =>
        [
            new CheckpointPlayBackOperation(EntryId(1), PositionSeconds: 30, IsPlaying: true),
            new EndedPlayBackOperation(EntryId(1))
        ];

        public static TheoryData<PlayBackOperation> QueueOperations =>
        [
            new StartPlayBackOperation(_context, new BeginningPlayBackStart()),
            new InsertPlayBackOperation(_context, PlayBackQueuePlacement.Next),
            new SelectPlayBackOperation(EntryId(2)),
            new NextPlayBackOperation(EntryId(1)),
            new PreviousPlayBackOperation(),
            new MovePlayBackOperation(EntryId(2), EntryId(1)),
            new MoveToEndPlayBackOperation(EntryId(1)),
            new RemovePlayBackOperation(EntryId(2)),
            new ClearPlayBackOperation(),
            new TakeOverPlayBackOperation(),
            new TransferPlayBackOperation(Guid.Empty)
        ];

        [Theory]
        [MemberData(nameof(AbsoluteOperations))]
        public void AnOperationWithAnAbsoluteResultIsAlwaysRetried(PlayBackOperation operation)
        {
            Assert.True(ConflictedCommandPolicy.CanRetry(operation, _previous, _entryChanged));
            Assert.True(ConflictedCommandPolicy.CanRetry(operation, previous: null, current: null));
        }

        [Theory]
        [MemberData(nameof(EngineReports))]
        public void AReportOfTheEngineIsNeverRetried(PlayBackOperation operation) =>
            Assert.False(ConflictedCommandPolicy.CanRetry(operation, _previous, _previous));

        [Theory]
        [MemberData(nameof(QueueOperations))]
        public void AQueueOperationIsRetriedOnlyWhenNothingButThePositionChanged(PlayBackOperation operation)
        {
            Assert.True(ConflictedCommandPolicy.CanRetry(operation, _previous, _onlyPositionChanged));
            Assert.False(ConflictedCommandPolicy.CanRetry(operation, _previous, _entryChanged));
            Assert.False(ConflictedCommandPolicy.CanRetry(operation, previous: null, _previous));
            Assert.False(ConflictedCommandPolicy.CanRetry(operation, _previous, current: null));
        }

        [Fact]
        public void EveryOperationHasACase()
        {
            var covered = new[] { AbsoluteOperations, EngineReports, QueueOperations }
                .SelectMany(operations => operations.Select(row => row.Data.GetType()))
                .ToHashSet();
            var operations = typeof(PlayBackOperation).Assembly
                .GetTypes()
                .Where(type => type.IsSubclassOf(typeof(PlayBackOperation)));

            Assert.All(operations, type => Assert.Contains(type, covered));
        }
    }
}
