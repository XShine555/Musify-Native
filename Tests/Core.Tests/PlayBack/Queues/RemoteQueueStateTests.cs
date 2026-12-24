using Musify.Native.Core.PlayBack.Queues;

namespace Musify.Native.Core.Tests.PlayBack.Queues
{
    public sealed class RemoteQueueStateTests
    {
        [Fact]
        public void OnlyANewerSnapshotReplacesTheCurrentOne()
        {
            using var state = new RemoteQueueState();

            Assert.True(state.TryAdvance(RemoteQueueSnapshots.Create(2, null), state.Epoch));
            Assert.False(state.TryAdvance(RemoteQueueSnapshots.Create(2, null), state.Epoch));
            Assert.False(state.TryAdvance(RemoteQueueSnapshots.Create(1, null), state.Epoch));

            Assert.Equal(2, state.Snapshot?.Version);
        }

        [Fact]
        public void ANewEpochCancelsRequestsAndRejectsTheirLateAnswers()
        {
            using var state = new RemoteQueueState();
            using var request = state.BeginRequest(TestContext.Current.CancellationToken);
            state.TryAdvance(RemoteQueueSnapshots.Create(1, null), request.Epoch);

            state.StartNewEpoch();

            Assert.True(request.Token.IsCancellationRequested);
            Assert.False(state.IsCurrent(request.Epoch));
            Assert.Null(state.Snapshot);
            Assert.False(state.TryAdvance(RemoteQueueSnapshots.Create(2, null), request.Epoch));
        }

        [Fact]
        public void ADisposedStateRejectsNewRequests()
        {
            var state = new RemoteQueueState();
            using var request = state.BeginRequest(TestContext.Current.CancellationToken);

            state.Dispose();

            Assert.True(request.Token.IsCancellationRequested);
            Assert.Throws<ObjectDisposedException>(() => state.BeginRequest(TestContext.Current.CancellationToken));
        }
    }
}
