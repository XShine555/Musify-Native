using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class ShuffleOrderTests
    {
        [Fact]
        public void TheTrackThatPlaysNowOpensTheOrderAndEveryOtherTrackPlaysOnce()
        {
            var order = new ShuffleOrder(new ScriptedRandomSource(0, 1, 0));
            order.Rebuild(queueLength: 4, currentIndex: 2);

            var played = new List<int>();
            for (var step = 0; step < 3; step++)
                played.Add(order.MoveNext(repeat: false) ?? -1);

            Assert.DoesNotContain(2, played);
            Assert.Equal([0, 1, 3], played.Order());
            Assert.Null(order.MoveNext(repeat: false));
        }

        [Fact]
        public void PreviousWalksBackThroughTheOrderAndStopsAtItsStart()
        {
            var order = new ShuffleOrder(new ScriptedRandomSource(0));
            order.Rebuild(queueLength: 3, currentIndex: 0);
            var first = order.MoveNext(repeat: false);
            var second = order.MoveNext(repeat: false);

            Assert.Equal(first, order.MovePrevious());
            Assert.Equal(0, order.MovePrevious());
            Assert.Null(order.MovePrevious());
            Assert.Equal(first, order.MoveNext(repeat: false));
            Assert.Equal(second, order.MoveNext(repeat: false));
        }

        [Fact]
        public void RepeatStartsANewRoundThatDoesNotOpenWithTheTrackThatJustPlayed()
        {
            var order = new ShuffleOrder(new ScriptedRandomSource(0));
            order.Rebuild(queueLength: 3, currentIndex: 1);
            var last = 1;
            for (var step = 0; step < 2; step++)
                last = order.MoveNext(repeat: true) ?? -1;

            var next = order.MoveNext(repeat: true);

            Assert.NotNull(next);
            Assert.NotEqual(last, next);
        }

        [Fact]
        public void AnEmptyOrderHasNothingToPlay()
        {
            var order = new ShuffleOrder(new ScriptedRandomSource());
            order.Rebuild(queueLength: 0, currentIndex: -1);

            Assert.Null(order.MoveNext(repeat: true));
            Assert.Null(order.MovePrevious());
        }
    }
}
