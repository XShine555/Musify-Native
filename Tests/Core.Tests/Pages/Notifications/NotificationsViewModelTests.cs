using System.Net;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Notifications
{
    public sealed class NotificationsViewModelTests
    {
        [Fact]
        public async Task OnlyTheFirstLoadOfNotificationsIsPending()
        {
            var server = new LibraryServer
            {
                Intercept = request => request.RequestUri?.AbsolutePath switch
                {
                    "/api/notifications" => TestResponses.JsonText(
                        """{"items":[],"pageNumber":1,"hasNextPage":false}""", HttpStatusCode.OK),
                    "/api/notifications/unread-count" => TestResponses.Json(new { count = 0 }, HttpStatusCode.OK),
                    _ => null
                }
            };
            await using var host = new ViewModelHost(server, signedIn: true, new LocalOnlyQueue(), null, null);
            var notifications = host.ViewModel.Notifications;
            var response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            server.PathGates["/api/notifications"] = response.Task;

            var pending = notifications.LoadCommand.ExecuteAsync(null);
            try
            {
                Assert.True(notifications.IsPending);
            }
            finally
            {
                response.SetResult();
                await pending;
            }

            Assert.False(notifications.IsPending);

            response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            server.PathGates["/api/notifications"] = response.Task;
            pending = notifications.LoadCommand.ExecuteAsync(null);
            try
            {
                Assert.False(notifications.IsPending);
            }
            finally
            {
                response.SetResult();
                await pending;
            }
        }

        [Fact]
        public async Task ANotificationOfAnUnknownTypeKeepsTheListVisible()
        {
            var server = new LibraryServer
            {
                Intercept = request => request.RequestUri?.AbsolutePath switch
                {
                    "/api/notifications" => TestResponses.JsonText(
                        """
                        {"items":[{"id":"a0c9e311-4052-4388-9fba-4685b99f4142","type":"JamInvitation","actorUserId":"101","actorName":"Alex","resourceKind":"Jam","resourceId":"62773f43-e716-4358-8269-97d34ca349c5","resourceName":"Friday jam","createdAt":"1970-01-01T00:00:00Z","readAt":null}],"pageNumber":1,"hasNextPage":false}
                        """, HttpStatusCode.OK),
                    "/api/notifications/unread-count" => TestResponses.Json(new { count = 1 }, HttpStatusCode.OK),
                    _ => null
                }
            };
            await using var host = new ViewModelHost(server, signedIn: true, new LocalOnlyQueue(), null, null);
            var notifications = host.ViewModel.Notifications;

            await notifications.LoadCommand.ExecuteAsync(null);

            Assert.False(notifications.HasError);
            var item = Assert.Single(notifications.Items);
            Assert.Equal("Friday jam", item.Message);
            Assert.False(item.CanDecide);
        }

        [Fact]
        public async Task AcceptingAnInvitationMarksTheNotificationRead()
        {
            const string notificationId = "a0c9e311-4052-4388-9fba-4685b99f4142";
            const string resourceId = "62773f43-e716-4358-8269-97d34ca349c5";
            var isRead = false;
            var server = new LibraryServer
            {
                Intercept = request =>
                {
                    if (request.RequestUri?.AbsolutePath == "/api/notifications")
                    {
                        var readAt = isRead ? "\"1970-01-01T00:00:00Z\"" : "null";
                        return TestResponses.JsonText($$"""
                            {"items":[{"id":"{{notificationId}}","type":"CoAuthorInvitationReceived","actorUserId":"101","actorName":"Alex","resourceKind":"PlayList","resourceId":"{{resourceId}}","resourceName":"Focus","createdAt":"1970-01-01T00:00:00Z","readAt":{{readAt}}}],"pageNumber":1,"hasNextPage":false}
                            """, HttpStatusCode.OK);
                    }

                    if (request.RequestUri?.AbsolutePath == "/api/notifications/unread-count")
                        return TestResponses.Json(new { count = isRead ? 0 : 1 }, HttpStatusCode.OK);

                    if (request.RequestUri?.AbsolutePath == $"/api/playlists/{resourceId}/co-author-invitation/accept")
                    {
                        Assert.Equal(HttpMethod.Post, request.Method);
                        Assert.NotNull(request.Headers.Authorization);
                        return TestResponses.JsonText(
                            """{"userId":"102","name":"Invitee","status":"Accepted","invitedByUserId":"101","invitedAt":"1970-01-01T00:00:00Z"}""",
                            HttpStatusCode.OK);
                    }

                    if (request.RequestUri?.AbsolutePath == $"/api/notifications/{notificationId}/read")
                    {
                        Assert.Equal(HttpMethod.Post, request.Method);
                        isRead = true;
                        return TestResponses.Empty(HttpStatusCode.NoContent);
                    }

                    return null;
                }
            };
            await using var host = new ViewModelHost(server, signedIn: true, new LocalOnlyQueue(), null, null);
            var notifications = host.ViewModel.Notifications;

            await notifications.LoadCommand.ExecuteAsync(null);
            var item = Assert.Single(notifications.Items);
            Assert.True(item.CanDecide);
            Assert.Equal(1, notifications.UnreadCount);

            await notifications.AcceptCommand.ExecuteAsync(item);

            Assert.False(notifications.HasError);
            Assert.Equal(0, notifications.UnreadCount);
            var resolved = Assert.Single(notifications.Items);
            Assert.False(resolved.IsUnread);
            Assert.False(resolved.CanDecide);
        }
    }
}
