using Musify.Native.Core.PlayBack.Progress;

namespace Musify.Native.Core.Tests.PlayBack.Progress
{
    public sealed class OwnSeekEchoesTests
    {
        [Fact]
        public void AnOwnSeekEchoIsConsumedOnceWithTheOlderOnes()
        {
            var echoes = new OwnSeekEchoes();
            echoes.Remember(10);
            echoes.Remember(20);

            Assert.True(echoes.TryConsume(20.1));
            Assert.False(echoes.TryConsume(10));
            Assert.False(echoes.TryConsume(20));
        }
    }
}
