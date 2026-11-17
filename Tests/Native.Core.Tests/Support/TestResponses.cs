using System.Net;
using System.Text;
using System.Text.Json;
using Native.Core.Models;

namespace Native.Core.Tests.Support;

public static class TestResponses
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static HttpResponseMessage Json<T>(T value, HttpStatusCode statusCode = HttpStatusCode.OK) =>
        JsonText(JsonSerializer.Serialize(value, JsonOptions), statusCode);

    public static HttpResponseMessage JsonText(string value, HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(statusCode) { Content = new StringContent(value, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Page<T>(IReadOnlyList<T> items, int? totalCount = null,
        int pageNumber = 1, bool hasNextPage = false) =>
        Json(new Page<T>(items, pageNumber, 50, 1, totalCount ?? items.Count, pageNumber > 1, hasNextPage));

    public static HttpResponseMessage Empty(HttpStatusCode statusCode = HttpStatusCode.NoContent) => new(statusCode);
}
