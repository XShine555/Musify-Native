using System.Globalization;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Notifications;
using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Api
{
    sealed class NotificationsApi(MusifyApiHttp http) : INotificationsApi
    {
        public Task<Page<Notification>> GetNotificationsAsync(int pageNumber, CancellationToken cancellationToken) =>
            http.GetAsync<Page<Notification>>(
                $"notifications?pageNumber={pageNumber.ToString(CultureInfo.InvariantCulture)}",
                authenticated: true, cancellationToken);

        public async Task<int> GetUnreadCountAsync(CancellationToken cancellationToken)
        {
            var result = await http.GetAsync<UnreadNotificationCount>(
                "notifications/unread-count", authenticated: true, cancellationToken);

            return result.Count;
        }

        public Task MarkReadAsync(Guid notificationId, CancellationToken cancellationToken) =>
            http.SendNoContentAsync(
                HttpMethod.Post, $"notifications/{notificationId:D}/read", authenticated: true, cancellationToken);

        public Task MarkAllReadAsync(CancellationToken cancellationToken) =>
            http.SendNoContentAsync(HttpMethod.Post, "notifications/read-all", authenticated: true, cancellationToken);
    }
}
