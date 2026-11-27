using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin
{
    public sealed class AdminActivityItem
    {
        AdminActivityItem(AdminActivity activity, string change)
        {
            Activity = activity;
            Change = change;
            DateText = AdminFormat.ActivityDate(activity.OccurredAt);
        }

        public AdminActivity Activity { get; }

        public string Change { get; }

        public AdminResourceKind ResourceKind => Activity.ResourceKind;

        public string ResourceName => Activity.ResourceName;

        public string Actor => Activity.ActorName;

        public string Reason => Activity.Reason;

        public string DateText { get; }

        public string ActorAndDateText => $"{Actor}, {DateText}";

        // The placeholder artwork drawn in the resource tile.
        public string CoverKind => ResourceKind switch
        {
            AdminResourceKind.PlayList => "Playlist",
            AdminResourceKind.Album => "Album",
            _ => "Song"
        };

        // Entries about resources this client does not show are dropped.
        public static AdminActivityItem? Create(AdminActivity activity)
        {
            var change = AdminFormat.Change(activity.ResourceKind, activity.Change);
            return change == null ? null : new AdminActivityItem(activity, change);
        }

        public static IReadOnlyList<AdminActivityItem> CreateAll(IEnumerable<AdminActivity> activity) =>
            activity.Select(Create).OfType<AdminActivityItem>().ToArray();
    }
}
