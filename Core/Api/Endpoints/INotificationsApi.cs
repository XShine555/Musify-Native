using Musify.Native.Core.Models.Notifications;
using Musify.Native.Core.Models.Shared;

namespace Musify.Native.Core.Api.Endpoints
{
    public interface INotificationsApi
    {
        Task<Page<Notification>> GetNotificationsAsync(int pageNumber, CancellationToken cancellationToken);

        Task<int> GetUnreadCountAsync(CancellationToken cancellationToken);

        Task MarkReadAsync(Guid notificationId, CancellationToken cancellationToken);

        Task MarkAllReadAsync(CancellationToken cancellationToken);
    }
}
