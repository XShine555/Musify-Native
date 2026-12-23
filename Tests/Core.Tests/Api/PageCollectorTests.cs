using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Tests.Api
{
    public sealed class PageCollectorTests
    {
        [Fact]
        public async Task CollectAllJoinsEveryPageInOrder()
        {
            var requestedSizes = new List<int>();

            var items = await PageCollector.CollectAllAsync(
                (pageNumber, pageSize, _) =>
                {
                    requestedSizes.Add(pageSize);

                    return Task.FromResult(CreatePage(pageNumber, hasNextPage: pageNumber < 3, $"item {pageNumber}"));
                },
                TestContext.Current.CancellationToken);

            Assert.Equal(["item 1", "item 2", "item 3"], items);
            Assert.All(requestedSizes, size => Assert.Equal(MusifyApiHttp.DefaultPageSize, size));
        }

        [Fact]
        public async Task CollectAllRequestsTheAnnouncedPagesTogetherAndKeepsTheirOrder()
        {
            var secondPage = new TaskCompletionSource();
            var requested = new List<int>();

            var items = await PageCollector.CollectAllAsync(
                async (pageNumber, _, cancellationToken) =>
                {
                    requested.Add(pageNumber);
                    if (pageNumber == 2)
                        await secondPage.Task.WaitAsync(cancellationToken);
                    if (pageNumber == 3)
                        secondPage.SetResult();

                    return CreatePage(pageNumber, hasNextPage: pageNumber < 3, $"item {pageNumber}") with { PageCount = 3 };
                },
                TestContext.Current.CancellationToken);

            Assert.Equal([1, 2, 3], requested);
            Assert.Equal(["item 1", "item 2", "item 3"], items);
        }

        [Fact]
        public async Task CollectAllLimitsTheRequestsInFlight()
        {
            var sync = new Lock();
            var running = 0;
            var mostRunning = 0;

            await PageCollector.CollectAllAsync(
                async (pageNumber, _, _) =>
                {
                    lock (sync)
                        mostRunning = Math.Max(mostRunning, ++running);

                    await Task.Yield();

                    lock (sync)
                        running--;

                    return CreatePage(pageNumber, hasNextPage: pageNumber < 12, "item") with { PageCount = 12 };
                },
                TestContext.Current.CancellationToken);

            Assert.InRange(mostRunning, 1, 4);
        }

        [Fact]
        public async Task CollectAllRejectsAPageWithAnotherNumber()
        {
            var exception = await Assert.ThrowsAsync<InvalidDataException>(() => PageCollector.CollectAllAsync(
                (_, _, _) => Task.FromResult(CreatePage(pageNumber: 2, hasNextPage: false, "item")),
                TestContext.Current.CancellationToken));

            Assert.Contains("mismatched page number", exception.Message);
        }

        [Fact]
        public async Task CollectAllRejectsAnEmptyPageThatClaimsToHaveMore()
        {
            var exception = await Assert.ThrowsAsync<InvalidDataException>(() => PageCollector.CollectAllAsync(
                (pageNumber, _, _) => Task.FromResult(CreatePage(pageNumber, hasNextPage: true)),
                TestContext.Current.CancellationToken));

            Assert.Contains("empty page", exception.Message);
        }

        [Fact]
        public async Task CollectAllStopsAfterTheMaximumPageCount()
        {
            var requested = 0;

            await Assert.ThrowsAsync<InvalidDataException>(() => PageCollector.CollectAllAsync(
                (pageNumber, _, _) =>
                {
                    requested++;

                    return Task.FromResult(CreatePage(pageNumber, hasNextPage: true, "item"));
                },
                TestContext.Current.CancellationToken));

            Assert.Equal(PageCollector.MaximumPageCount, requested);
        }

        [Fact]
        public async Task CollectAllStopsWhenCancelled()
        {
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await Assert.ThrowsAsync<OperationCanceledException>(() => PageCollector.CollectAllAsync(
                (pageNumber, _, _) => Task.FromResult(CreatePage(pageNumber, hasNextPage: false, "item")),
                cancellation.Token));
        }

        static Page<string> CreatePage(int pageNumber, bool hasNextPage, params string[] items) =>
            new Page<string>(items, pageNumber, MusifyApiHttp.DefaultPageSize, 1, items.Length, false, hasNextPage);
    }
}
