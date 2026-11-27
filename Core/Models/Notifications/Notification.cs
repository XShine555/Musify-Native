using Musify.Native.Core.Models.CoAuthors;

namespace Musify.Native.Core.Models.Notifications
{
    public sealed record Notification(
        Guid Id,
        NotificationType Type,
        string ActorUserId,
        string ActorName,
        CoAuthorResource ResourceKind,
        Guid ResourceId,
        string ResourceName,
        DateTime CreatedAt,
        DateTime? ReadAt);
}
