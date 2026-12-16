using System.Globalization;
using System.Text;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Notifications;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Pages.Notifications
{
    public sealed record NotificationItem(Notification Notification, bool IsResolved, TimeProvider TimeProvider)
    {
        static readonly CompositeFormat _received = CompositeFormat.Parse(UiText.InvitationReceived);

        static readonly CompositeFormat _accepted = CompositeFormat.Parse(UiText.InvitationAccepted);

        static readonly CompositeFormat _rejected = CompositeFormat.Parse(UiText.InvitationRejected);

        static readonly CompositeFormat _removed = CompositeFormat.Parse(UiText.CoAuthorRemoved);

        static readonly CompositeFormat _left = CompositeFormat.Parse(UiText.CoAuthorLeft);

        static readonly CompositeFormat _minutesAgo = CompositeFormat.Parse(UiText.MinutesAgo);

        static readonly CompositeFormat _hoursAgo = CompositeFormat.Parse(UiText.HoursAgo);

        static readonly CompositeFormat _daysAgo = CompositeFormat.Parse(UiText.DaysAgo);

        public bool IsUnread => !Notification.ReadAt.HasValue;

        public bool IsInvitation => Notification.Type == NotificationType.CoAuthorInvitationReceived;

        public bool CanDecide => IsInvitation && !IsResolved;

        // Two letters of the actor's name, like the avatar of the WebApp notification row.
        public string Initials => NameInitials.FromName(Notification.ActorName);

        public string Meta => Describe(TimeProvider.GetUtcNow().UtcDateTime);

        public string Describe(DateTime now)
        {
            var age = now - Notification.CreatedAt.ToUniversalTime();
            var ageText = age < TimeSpan.FromMinutes(1) ? UiText.JustNow
                : age < TimeSpan.FromHours(1) ? string.Format(CultureInfo.CurrentCulture, _minutesAgo, (int)age.TotalMinutes)
                : age < TimeSpan.FromDays(1) ? string.Format(CultureInfo.CurrentCulture, _hoursAgo, (int)age.TotalHours)
                : (int)age.TotalDays == 1 ? UiText.OneDayAgo
                : string.Format(CultureInfo.CurrentCulture, _daysAgo, (int)age.TotalDays);
            var kind = Notification.ResourceKind switch
            {
                CoAuthorResource.Track => UiText.Song,
                CoAuthorResource.Playlist => UiText.Playlist,
                _ => string.Empty
            };

            return kind.Length == 0 ? ageText : UiTextFormatter.Format(UiText.MetadataPairFormat, ageText, kind);
        }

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
