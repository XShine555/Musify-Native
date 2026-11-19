using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Tests.Workflows
{
    static class WorkflowResponses
    {
        public const string TrackJson = """
            {"id":"ad2175f7-c6b8-48f0-97ac-a3b78e162176","title":"Owned song","artist":"Artist","audioStatus":"Completed","duration":123,"listensCount":1,"createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z","ownerUserId":"owner","tags":[],"isExplicit":false}
            """;

        public const string SearchPage =
            "{\"items\":[{\"track\":"
            + TrackJson
            + "}],\"pageNumber\":1,\"pageSize\":50,\"pageCount\":1,\"totalItemCount\":1,\"hasPreviousPage\":false,\"hasNextPage\":false}";

        public static string Page(string items) =>
            "{\"items\":["
            + items
            + "],\"pageNumber\":1,\"pageSize\":50,\"pageCount\":1,\"totalItemCount\":1,\"hasPreviousPage\":false,\"hasNextPage\":false}";
    }
}
