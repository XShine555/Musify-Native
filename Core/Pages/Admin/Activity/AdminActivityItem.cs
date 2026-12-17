using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Lists;

namespace Musify.Native.Core.Pages.Admin.Activity
{
    public sealed class AdminActivityItem
    {
        AdminActivityItem(AdminActivity activity, string change)
        {
            Activity = activity;
            Change = change;
            DateText = AdminDisplayFormat.ActivityDate(activity.OccurredAt);
        }

        public AdminActivity Activity { get; }

        public string Change { get; }

        public AdminResourceKind ResourceKind => Activity.ResourceKind;

        public string ResourceName => Activity.ResourceName;

        public string Actor => Activity.ActorName;

        public string Reason => Activity.Reason;

        public string DateText { get; }

        public string ActorAndDateText => UiTextFormatter.Format(UiText.CommaSeparatedPairFormat, Actor, DateText);

        // The placeholder artwork drawn in the resource tile.
        public string CoverKind => ResourceKind switch
        {
            AdminResourceKind.Playlist => "Playlist",
            AdminResourceKind.Album => "Album",
            _ => "Song"
        };

        // Entries about resources this client does not show are dropped.
        public static AdminActivityItem? Create(AdminActivity activity)
        {
            var change = AdminDisplayFormat.Change(activity.ResourceKind, activity.Change);
            return change == null ? null : new AdminActivityItem(activity, change);
        }

        public static IReadOnlyList<AdminActivityItem> CreateAll(IEnumerable<AdminActivity> activity) =>
            activity.Select(Create).OfType<AdminActivityItem>().ToArray();
    }
}
