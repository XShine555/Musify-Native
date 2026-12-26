using System.Net;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Notifications;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Notifications
{
    public sealed class NotificationActionsTests
    {
        [Fact]
        public async Task RejectingAnInvitationResolvesItAndMarksItRead()
        {
            var server = new NotificationsServer(invitations: 1);
            await using var host = new ViewModelHost(server.Library, signedIn: true);
            var notifications = await LoadAsync(host);
            var accepted = 0;
            notifications.PlaylistInvitationAccepted += () => accepted++;

            await notifications.RejectCommand.ExecuteAsync(notifications.Items[0]);

            Assert.Equal(
                [NotificationsServer.InvitationPath(1, "reject"), NotificationsServer.ReadPath(1)],
                server.Writes);
            var item = Assert.Single(notifications.Items);
            Assert.False(item.CanDecide);
            Assert.False(item.IsUnread);
            Assert.False(notifications.HasUnread);
            Assert.False(notifications.HasError);
            Assert.Equal(0, accepted);
        }

        [Theory]
        [InlineData(HttpStatusCode.NotFound, "accept")]
        [InlineData(HttpStatusCode.Conflict, "accept")]
        [InlineData(HttpStatusCode.NotFound, "reject")]
        [InlineData(HttpStatusCode.Conflict, "reject")]
        public async Task AnInvitationThatNoLongerExistsIsResolvedWithAnExplanation(
            HttpStatusCode status,
            string decision)
        {
            var server = new NotificationsServer(invitations: 1);
            server.Failures[NotificationsServer.InvitationPath(1, decision)] = status;
            await using var host = new ViewModelHost(server.Library, signedIn: true);
            var notifications = await LoadAsync(host);
            var accepted = 0;
            notifications.PlaylistInvitationAccepted += () => accepted++;
            var command = decision == "accept" ? notifications.AcceptCommand : notifications.RejectCommand;

            await command.ExecuteAsync(notifications.Items[0]);

            Assert.Equal(UiText.InvitationUnavailable, notifications.Error);
            var item = Assert.Single(notifications.Items);
            Assert.False(item.CanDecide);
            Assert.False(item.IsUnread);
            Assert.Equal(0, accepted);
        }

        [Fact]
        public async Task AServerFailureKeepsTheInvitationOpenForAnotherTry()
        {
            var server = new NotificationsServer(invitations: 1);
            var path = NotificationsServer.InvitationPath(1, "accept");
            server.Failures[path] = HttpStatusCode.InternalServerError;
            await using var host = new ViewModelHost(server.Library, signedIn: true);
            var notifications = await LoadAsync(host);

            await notifications.AcceptCommand.ExecuteAsync(notifications.Items[0]);

            Assert.Equal(UiText.ServiceUnavailable, notifications.Error);
            Assert.False(notifications.IsBusy);
            Assert.True(notifications.Items[0].CanDecide);

            server.Failures.Clear();
            await notifications.AcceptCommand.ExecuteAsync(notifications.Items[0]);

            Assert.False(notifications.HasError);
            Assert.False(notifications.Items[0].CanDecide);
        }

        [Fact]
        public async Task ADecisionThatWasNotMarkedReadIsNotSentAgain()
        {
            var server = new NotificationsServer(invitations: 1);
            server.Failures[NotificationsServer.ReadPath(1)] = HttpStatusCode.InternalServerError;
            await using var host = new ViewModelHost(server.Library, signedIn: true);
            var notifications = await LoadAsync(host);
            var invitation = notifications.Items[0];

            await notifications.AcceptCommand.ExecuteAsync(invitation);
            Assert.True(notifications.HasError);
            server.Failures.Clear();
            await notifications.AcceptCommand.ExecuteAsync(invitation);

            Assert.Single(server.Writes, path => path == NotificationsServer.InvitationPath(1, "accept"));
            Assert.False(notifications.HasError);
            Assert.False(notifications.HasUnread);
        }

        [Fact]
        public async Task MarkingEverythingReadClearsTheUnreadCount()
        {
            var server = new NotificationsServer(invitations: 2);
            await using var host = new ViewModelHost(server.Library, signedIn: true);
            var notifications = await LoadAsync(host);
            Assert.Equal(2, notifications.UnreadCount);

            await notifications.MarkAllReadCommand.ExecuteAsync(null);

            Assert.Equal(0, notifications.UnreadCount);
            Assert.All(notifications.Items, item => Assert.False(item.IsUnread));
            Assert.All(notifications.Items, item => Assert.True(item.CanDecide));
        }

        [Fact]
        public async Task LoadingMoreAppendsTheNextPageUntilTheLastOne()
        {
            var server = new NotificationsServer(invitations: 3);
            await using var host = new ViewModelHost(server.Library, signedIn: true);
            var notifications = await LoadAsync(host);
            Assert.Equal(2, notifications.Items.Count);
            Assert.True(notifications.HasMore);

            await notifications.LoadMoreCommand.ExecuteAsync(null);

            Assert.Equal(
                [1, 2, 3],
                notifications.Items.Select(item => IndexOf(item)));
            Assert.False(notifications.HasMore);
            var requests = server.Library.Requests.Count;

            await notifications.LoadMoreCommand.ExecuteAsync(null);

            Assert.Equal(requests, server.Library.Requests.Count);
        }

        [Fact]
        public async Task AFailedRefreshKeepsTheListAndExplainsTheFailure()
        {
            var server = new NotificationsServer(invitations: 1);
            await using var host = new ViewModelHost(server.Library, signedIn: true);
            var notifications = await LoadAsync(host);
            server.Failures["/api/notifications"] = HttpStatusCode.InternalServerError;

            await notifications.LoadCommand.ExecuteAsync(null);

            Assert.Equal(UiText.ServiceUnavailable, notifications.Error);
            Assert.Single(notifications.Items);
            Assert.False(notifications.IsBusy);
        }

        static int IndexOf(NotificationItem item) =>
            Enumerable.Range(1, 3).Single(number => NotificationsServer.NotificationId(number) == item.Notification.Id);

        static async Task<NotificationsViewModel> LoadAsync(ViewModelHost host)
        {
            var notifications = host.ViewModel.Notifications;
            await notifications.LoadCommand.ExecuteAsync(null);

            return notifications;
        }
    }
}
