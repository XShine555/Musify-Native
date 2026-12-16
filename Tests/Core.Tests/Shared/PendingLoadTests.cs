using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Tests.Shared
{
    public sealed class PendingLoadTests
    {
        [Fact]
        public void ALoadWithoutContentIsPendingUntilItEnds()
        {
            var load = new PendingLoad();
            var changes = new List<bool>();
            load.PropertyChanged += (_, _) => changes.Add(load.IsPending);

            load.Begin(hasContent: false).Dispose();

            Assert.Equal([true, false], changes);
        }

        [Fact]
        public void ReloadingContentIsNeverPending()
        {
            var load = new PendingLoad();

            using var reload = load.Begin(hasContent: true);

            Assert.False(load.IsPending);
        }

        [Fact]
        public void OverlappingLoadsStayPendingUntilTheLastOneEnds()
        {
            var load = new PendingLoad();
            var first = load.Begin(hasContent: false);
            var second = load.Begin(hasContent: false);

            first.Dispose();
            first.Dispose();

            Assert.True(load.IsPending);
            second.Dispose();
            Assert.False(load.IsPending);
        }
    }
}
