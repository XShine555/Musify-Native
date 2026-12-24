using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Services.Ui;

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

        public IconKind CoverKind => ResourceKind switch
        {
            AdminResourceKind.Playlist => IconKind.Playlist,
            AdminResourceKind.Album => IconKind.Album,
            _ => IconKind.Song
        };

        public static AdminActivityItem? Create(AdminActivity activity)
        {
            var change = AdminDisplayFormat.Change(activity.ResourceKind, activity.Change);
            return change == null ? null : new AdminActivityItem(activity, change);
        }

        public static IReadOnlyList<AdminActivityItem> CreateAll(IEnumerable<AdminActivity> activity) =>
            activity.Select(Create).OfType<AdminActivityItem>().ToArray();
    }
}
