using System.Text.Json;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Notifications;
using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Tests.Contracts
{
    public sealed class PlaylistWireNameTests
    {
        const string NotificationJson = """
            {"items":[{"id":"10000000-0000-0000-0000-000000000001","type":"CoAuthorInvitationReceived","actorUserId":"101","actorName":"Alex","resourceKind":"PlayList","resourceId":"10000000-0000-0000-0000-000000000002","resourceName":"Focus","createdAt":"1970-01-01T00:00:00Z","readAt":null}],"pageNumber":1,"hasNextPage":false}
            """;

        [Fact]
        public void CoAuthorResourceReadsTheBackendPlaylistName()
        {
            var notification = JsonSerializer.Deserialize(NotificationJson, MusifyJsonContext.Default.PageNotification);

            Assert.Equal(CoAuthorResource.Playlist, notification?.Items.Single().ResourceKind);
        }

        [Fact]
        public void CoAuthorResourceWritesTheBackendPlaylistName()
        {
            var notification = JsonSerializer.Deserialize(NotificationJson, MusifyJsonContext.Default.PageNotification);

            var json = JsonSerializer.Serialize(notification, MusifyJsonContext.Default.PageNotification);

            Assert.Contains("\"resourceKind\":\"PlayList\"", json);
        }

        [Fact]
        public void AdminResourceKindWritesTheBackendPlaylistName()
        {
            var activity = new AdminActivity(
                Guid.Empty,
                "101",
                "Alex",
                AdminResourceKind.Playlist,
                Guid.Empty,
                "Focus",
                AdminChange.Updated,
                "Reason",
                DateTime.UnixEpoch);

            var page = new Page<AdminActivity>([activity], 1, 1, 1, 1, false, false);

            var json = JsonSerializer.Serialize(page, MusifyJsonContext.Default.PageAdminActivity);

            Assert.Contains("\"resourceKind\":\"PlayList\"", json);
        }

        [Fact]
        public void AdminOverviewReadsTheBackendPlaylistCount()
        {
            const string json = """{"trackCount":1,"playListCount":7,"albumCount":3,"recentActivity":[]}""";

            var overview = JsonSerializer.Deserialize(json, MusifyJsonContext.Default.AdminOverview);

            Assert.Equal(7, overview?.PlaylistCount);
        }
    }
}
