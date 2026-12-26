using System.Net;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Notifications;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Notifications
{
    sealed class NotificationsServer
    {
        const int PageSize = 2;

        const string ListPath = "/api/notifications";

        const string ReadSuffix = "/read";

        readonly List<Notification> _notifications = [];

        public NotificationsServer(int invitations)
        {
            for (var number = 1; number <= invitations; number++)
                _notifications.Add(CreateInvitation(number));

            Library = new LibraryServer { Intercept = Respond };
        }

        public LibraryServer Library { get; }

        public Dictionary<string, HttpStatusCode> Failures { get; } = [];

        public IReadOnlyList<string> Writes => Library.Requests
            .Where(request => request.Method == HttpMethod.Post)
            .Select(request => request.Path)
            .ToArray();

        public static Guid NotificationId(int number) => Guid.Parse($"a0000000-0000-0000-0000-{number:000000000000}");

        public static string InvitationPath(int number, string decision) =>
            $"/api/playlists/{ResourceId(number):D}/co-author-invitation/{decision}";

        public static string ReadPath(int number) => $"{ListPath}/{NotificationId(number):D}{ReadSuffix}";

        static Guid ResourceId(int number) => Guid.Parse($"b0000000-0000-0000-0000-{number:000000000000}");

        static Notification CreateInvitation(int number) => new Notification(
            NotificationId(number),
            NotificationType.CoAuthorInvitationReceived,
            "101",
            "Alex",
            CoAuthorResource.Playlist,
            ResourceId(number),
            $"Playlist {number}",
            DateTime.UnixEpoch,
            ReadAt: null);

        HttpResponseMessage? Respond(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (Failures.TryGetValue(path, out var status))
                return TestResponses.Empty(status);

            if (path == ListPath)
                return ReadPage(request.RequestUri.Query);

            if (path == $"{ListPath}/unread-count")
                return TestResponses.Json(
                    new { count = _notifications.Count(item => !item.ReadAt.HasValue) },
                    HttpStatusCode.OK);

            if (path == $"{ListPath}/read-all")
                return MarkRead(_ => true);

            if (path.StartsWith(ListPath, StringComparison.Ordinal) && path.EndsWith(ReadSuffix, StringComparison.Ordinal))
                return MarkRead(item => path == $"{ListPath}/{item.Id:D}{ReadSuffix}");

            if (path.EndsWith("/co-author-invitation/reject", StringComparison.Ordinal))
                return TestResponses.Empty(HttpStatusCode.NoContent);

            return path.EndsWith("/co-author-invitation/accept", StringComparison.Ordinal)
                ? TestResponses.JsonText(
                    """{"userId":"102","name":"Invitee","status":"Accepted","invitedByUserId":"101","invitedAt":"1970-01-01T00:00:00Z"}""",
                    HttpStatusCode.OK)
                : null;
        }

        HttpResponseMessage ReadPage(string query)
        {
            var parameters = System.Web.HttpUtility.ParseQueryString(query);
            var pageNumber = int.Parse(parameters["pageNumber"]!, System.Globalization.CultureInfo.InvariantCulture);
            var skipped = (pageNumber - 1) * PageSize;
            var items = _notifications.Skip(skipped).Take(PageSize).Select(item => new
            {
                item.Id,
                type = item.Type.ToString(),
                item.ActorUserId,
                item.ActorName,
                resourceKind = "PlayList",
                item.ResourceId,
                item.ResourceName,
                item.CreatedAt,
                item.ReadAt
            }).ToArray();

            return TestResponses.Json(
                new { items, pageNumber, hasNextPage = skipped + items.Length < _notifications.Count },
                HttpStatusCode.OK);
        }

        HttpResponseMessage MarkRead(Predicate<Notification> isRead)
        {
            for (var index = 0; index < _notifications.Count; index++)
            {
                if (isRead(_notifications[index]))
                    _notifications[index] = _notifications[index] with { ReadAt = DateTime.UnixEpoch };
            }

            return TestResponses.Empty(HttpStatusCode.NoContent);
        }
    }
}
