using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Api.Http
{
    public static class PageCollector
    {
        public const int MaximumPageCount = 1000;

        const int MaximumConcurrentPages = 4;

        public static async Task<IReadOnlyList<T>> CollectAllAsync<T>(
            Func<int, int, CancellationToken, Task<Page<T>>> fetchPage,
            CancellationToken cancellationToken)
        {
            var firstPage = await FetchFirstPageAsync(fetchPage, cancellationToken);

            return await CollectRemainingAsync(firstPage, fetchPage, cancellationToken);
        }

        public static Task<Page<T>> FetchFirstPageAsync<T>(
            Func<int, int, CancellationToken, Task<Page<T>>> fetchPage,
            CancellationToken cancellationToken) =>
            FetchPageAsync(fetchPage, pageNumber: 1, cancellationToken);

        public static async Task<IReadOnlyList<T>> CollectRemainingAsync<T>(
            Page<T> firstPage,
            Func<int, int, CancellationToken, Task<Page<T>>> fetchPage,
            CancellationToken cancellationToken)
        {
            var items = new List<T>(firstPage.Items);
            if (!firstPage.HasNextPage)
                return items;

            var pageNumber = 2;
            while (pageNumber <= MaximumPageCount)
            {
                var announcedPageCount = Math.Min(firstPage.PageCount, MaximumPageCount) - pageNumber + 1;
                var batchSize = Math.Clamp(announcedPageCount, 1, MaximumConcurrentPages);
                var pages = await Task.WhenAll(
                    Enumerable.Range(pageNumber, batchSize)
                        .Select(number => FetchPageAsync(fetchPage, number, cancellationToken)));

                foreach (var page in pages)
                {
                    items.AddRange(page.Items);
                    if (!page.HasNextPage)
                        return items;
                }

                pageNumber += batchSize;
            }

            throw new InvalidDataException(
                $"The Musify API returned more than {MaximumPageCount} pages.");
        }

        static async Task<Page<T>> FetchPageAsync<T>(
            Func<int, int, CancellationToken, Task<Page<T>>> fetchPage,
            int pageNumber,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var page = await fetchPage(pageNumber, MusifyApiHttp.DefaultPageSize, cancellationToken);
            if (page.PageNumber != pageNumber)
                throw new InvalidDataException("The Musify API returned a mismatched page number.");

            if (page.HasNextPage && page.Items.Count == 0)
                throw new InvalidDataException(
                    "The Musify API returned an empty page that claims to have more results.");

            return page;
        }
    }
}
