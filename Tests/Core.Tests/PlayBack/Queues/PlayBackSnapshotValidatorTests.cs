using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack.Queues
{
    public sealed class PlayBackSnapshotValidatorTests
    {
        [Fact]
        public void AQueueWithTheSameTrackTwiceIsValid()
        {
            var snapshot = CreateValid();
            var repeated = snapshot.State.Items[0] with { Id = EntryId(9) };

            PlayBackSnapshotValidator.Validate(
                snapshot with { State = snapshot.State with { Items = [.. snapshot.State.Items, repeated] } });
        }

        [Fact]
        public void AnEmptyQueueIsValid() =>
            PlayBackSnapshotValidator.Validate(CreateEmpty());

        [Fact]
        public void ANegativeVersionIsRejected() => AssertRejected(CreateValid() with { Version = -1 });

        [Fact]
        public void RepeatedEntriesAreRejected()
        {
            var snapshot = CreateValid();

            AssertRejected(snapshot with
            {
                State = snapshot.State with { Items = [snapshot.State.Items[0], snapshot.State.Items[0]] }
            });
        }

        [Fact]
        public void ACurrentEntryOutsideTheQueueIsRejected() =>
            AssertRejected(ChangeState(state => state with { CurrentEntryId = EntryId(9) }));

        [Fact]
        public void AnEntryWithoutItsTrackIsRejected() => AssertRejected(CreateValid() with { Tracks = [Track(1)] });

        [Theory]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void AnInvalidPositionIsRejected(double positionSeconds) =>
            AssertRejected(ChangeState(state => state with { PositionSeconds = positionSeconds }));

        [Fact]
        public void ANegativePositionRevisionIsRejected() =>
            AssertRejected(ChangeState(state => state with { PositionRevision = -1 }));

        [Theory]
        [InlineData("""{"version":1,"tracks":[]}""")]
        [InlineData("""{"version":1,"state":{"items":[]}}""")]
        [InlineData("""{"version":1,"state":{},"tracks":[]}""")]
        [InlineData("""{"version":1,"state":{"items":[null]},"tracks":[]}""")]
        [InlineData("""{"version":1,"state":{"items":[]},"tracks":[null]}""")]
        public void AnIncompleteResponseIsRejected(string json)
        {
            var snapshot = System.Text.Json.JsonSerializer.Deserialize(
                json,
                PlayBackJsonContext.Default.PlayBackSnapshot);

            Assert.NotNull(snapshot);
            AssertRejected(snapshot);
        }

        [Fact]
        public async Task AnInvalidSnapshotFromTheHubIsReportedAndNeverReplacesTheQueue()
        {
            using var http = new HttpClient(new RemoteQueueHandler());
            var presence = new FakePlayBackPresence();
            await using var remote = TestRemoteQueue.Create(
                http,
                new TestAuthentication(new AuthenticatedUser("owner", "Owner")),
                presence);
            var errors = new List<Exception>();
            remote.Error += errors.Add;
            var valid = CreateValid();
            presence.RaiseQueueSnapshot(valid);

            presence.RaiseQueueSnapshot(valid with { Version = valid.Version + 1, Tracks = [] });

            Assert.IsType<InvalidDataException>(Assert.Single(errors));
            Assert.Equal(valid.Version, remote.Snapshot?.Version);
        }

        static void AssertRejected(PlayBackSnapshot snapshot) =>
            Assert.Throws<InvalidDataException>(() => PlayBackSnapshotValidator.Validate(snapshot));

        static PlayBackSnapshot ChangeState(Func<PlayBackState, PlayBackState> change)
        {
            var snapshot = CreateValid();

            return snapshot with { State = change(snapshot.State) };
        }

        static PlayBackSnapshot CreateValid() => CreateQueue([1, 2], current: 1);

        static PlayBackSnapshot CreateEmpty() => CreateQueue([], current: null);

        static PlayBackSnapshot CreateQueue(IReadOnlyList<int> entries, int? current) => Create(
            version: 1,
            entries,
            current,
            activeDevice: null,
            isPlaying: false,
            positionSeconds: 0,
            positionRevision: 0,
            shuffle: false,
            repeat: PlayBackRepeatMode.Off);
    }
}
