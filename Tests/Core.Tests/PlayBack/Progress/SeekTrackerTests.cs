using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.PlayBack.Progress;

namespace Musify.Native.Core.Tests.PlayBack.Progress
{
    public sealed class SeekTrackerTests
    {
        readonly FakeTimeProvider _time = new FakeTimeProvider();

        [Fact]
        public void AStalePositionIsIgnoredUntilTheEngineReachesTheTarget()
        {
            var seeks = new SeekTracker(_time);
            seeks.Begin(targetSeconds: 60, previousPositionSeconds: 10);

            Assert.True(seeks.IsWaitingFor(10));
            Assert.True(seeks.IsWaitingFor(12));
            Assert.False(seeks.IsWaitingFor(60.2));
        }

        [Fact]
        public void AnUnconfirmedSeekStopsWaitingAfterTheTimeout()
        {
            var seeks = new SeekTracker(_time);
            seeks.Begin(targetSeconds: 60, previousPositionSeconds: 10);

            _time.Advance(TimeSpan.FromSeconds(3));

            Assert.False(seeks.IsWaitingFor(10));
        }

        [Fact]
        public void AnOwnSeekEchoIsConsumedOnceWithTheOlderOnes()
        {
            var seeks = new SeekTracker(_time);
            seeks.RememberOwn(10);
            seeks.RememberOwn(20);

            Assert.True(seeks.TryConsumeOwnEcho(20.1));
            Assert.False(seeks.TryConsumeOwnEcho(10));
            Assert.False(seeks.TryConsumeOwnEcho(20));
        }
    }
}
