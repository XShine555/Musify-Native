using System.Text.Json.Serialization;

using Native.Models;

namespace Native.Services;

internal sealed record AlbumSearchPage(IReadOnlyList<AlbumSearchItem> Items, int PageNumber, int PageSize, int PageCount, int TotalItemCount, bool HasPreviousPage, bool HasNextPage);
