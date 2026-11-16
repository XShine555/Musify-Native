using System.Text.Json.Serialization;

using Native.Core.Models;

namespace Native.Core.Services;

internal sealed record AlbumSearchPage(IReadOnlyList<AlbumSearchItem> Items, int PageNumber, int PageSize, int PageCount, int TotalItemCount, bool HasPreviousPage, bool HasNextPage);
