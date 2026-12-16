using System.Globalization;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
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

        static readonly System.Text.CompositeFormat _minutesAgo =
            System.Text.CompositeFormat.Parse(UiText.MinutesAgo);
        static readonly System.Text.CompositeFormat _hoursAgo =
            System.Text.CompositeFormat.Parse(UiText.HoursAgo);
        static readonly System.Text.CompositeFormat _daysAgo =
            System.Text.CompositeFormat.Parse(UiText.DaysAgo);

        public bool IsUnread => !Notification.ReadAt.HasValue;

        public bool IsInvitation => Notification.Type == NotificationType.CoAuthorInvitationReceived;

        public bool CanDecide => IsInvitation && !IsResolved;

        // Two letters of the actor's name, like the avatar of the WebApp notification row.
        public string Initials => string.Concat(Notification.ActorName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(2).Select(part => char.ToUpperInvariant(part[0])));

        public string Meta => Describe(DateTime.UtcNow);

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
                CoAuthorResource.Track => UiText.NotificationSong,
                CoAuthorResource.PlayList => UiText.NotificationPlaylist,
                _ => string.Empty
            };

            return kind.Length == 0 ? ageText : $"{ageText} · {kind}";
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
