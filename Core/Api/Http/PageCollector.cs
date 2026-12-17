using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Api.Http
{
    // Reads every page of a paged resource. The checks stop a misbehaving API from looping the client forever.
    public static class PageCollector
    {
        public const int MaximumPageCount = 1000;

        public static async Task<IReadOnlyList<T>> CollectAllAsync<T>(
            Func<int, int, CancellationToken, Task<Page<T>>> fetchPage,
            CancellationToken cancellationToken)
        {
            var items = new List<T>();
            for (var pageNumber = 1; pageNumber <= MaximumPageCount; pageNumber++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var page = await fetchPage(pageNumber, MusifyApiHttp.DefaultPageSize, cancellationToken);
                if (page.PageNumber != pageNumber)
                    throw new InvalidDataException("The Musify API returned a mismatched page number.");

                if (page.HasNextPage && page.Items.Count == 0)
                    throw new InvalidDataException(
                        "The Musify API returned an empty page that claims to have more results.");

                items.AddRange(page.Items);
                if (!page.HasNextPage)
                    return items;
            }

            throw new InvalidDataException(
                $"The Musify API returned more than {MaximumPageCount} pages.");
        }
    }
}
