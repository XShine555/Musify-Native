using System.Net;
using System.Text;
using System.Text.Json;
using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Tests.Support
{
    public static class TestResponses
    {
        static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        public static HttpResponseMessage Json<T>(T value, HttpStatusCode statusCode) =>
            JsonText(JsonSerializer.Serialize(value, _jsonOptions), statusCode);

        public static HttpResponseMessage JsonText(string value, HttpStatusCode statusCode) =>
            new HttpResponseMessage(statusCode) { Content = new StringContent(value, Encoding.UTF8, "application/json") };

        public static HttpResponseMessage Page<T>(IReadOnlyList<T> items, int? totalCount,
            int pageNumber, bool hasNextPage) =>
            Json(
                new Page<T>(items, pageNumber, 50, 1, totalCount ?? items.Count, pageNumber > 1, hasNextPage),
                statusCode: HttpStatusCode.OK);

        public static HttpResponseMessage Empty(HttpStatusCode statusCode) => new HttpResponseMessage(statusCode);
    }
}
