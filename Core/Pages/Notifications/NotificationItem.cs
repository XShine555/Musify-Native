using System.Globalization;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Notifications;

namespace Musify.Native.Core.Pages.Notifications
{
    public sealed record NotificationItem(Notification Notification, bool IsResolved)
    {
        static readonly System.Text.CompositeFormat _received =
            System.Text.CompositeFormat.Parse(UiText.InvitationReceived);
        static readonly System.Text.CompositeFormat _accepted =
            System.Text.CompositeFormat.Parse(UiText.InvitationAccepted);
        static readonly System.Text.CompositeFormat _rejected =
            System.Text.CompositeFormat.Parse(UiText.InvitationRejected);
        static readonly System.Text.CompositeFormat _removed =
            System.Text.CompositeFormat.Parse(UiText.CoAuthorRemoved);
        static readonly System.Text.CompositeFormat _left =
            System.Text.CompositeFormat.Parse(UiText.CoAuthorLeft);

        public bool IsUnread => !Notification.ReadAt.HasValue;

        public bool IsInvitation => Notification.Type == NotificationType.CoAuthorInvitationReceived;

        public bool CanDecide => IsInvitation && !IsResolved;

        public string Message
        {
            get
            {
                var format = Notification.Type switch
                {
                    NotificationType.CoAuthorInvitationReceived => _received,
                    NotificationType.CoAuthorInvitationAccepted => _accepted,
                    NotificationType.CoAuthorInvitationRejected => _rejected,
                    NotificationType.CoAuthorRemoved => _removed,
                    NotificationType.CoAuthorLeft => _left,
                    _ => null
                };

                return format == null ? Notification.ResourceName :
                    string.Format(CultureInfo.CurrentCulture, format, Notification.ActorName, Notification.ResourceName);
            }
        }
    }
}
