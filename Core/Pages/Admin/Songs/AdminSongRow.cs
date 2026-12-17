using Musify.Native.Core.Api;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Pages.Admin.Songs
{
    public sealed class AdminSongRow(AdminTrack track, CoverSource cover)
    {
        public AdminTrack Track { get; } = track;

        public Guid Id => Track.Id;

        public string Title => Track.Title;

        public string Owner => Track.OwnerName;

        public IReadOnlyList<string> Genres => Track.Tags;

        public IReadOnlyList<string> Contributors { get; } = [track.OwnerName, .. track.CoAuthors.Select(coAuthor => coAuthor.Name)];

        // A song is only playable once its audio is processed and it is not being removed.
        public bool IsPublished => Track.AudioStatus == TrackAudioStatus.Completed
            && Track.LifeCycleStatus == LifeCycleStatus.Active;

        public string StatusText => AdminDisplayFormat.PublicationStatus(IsPublished);

        public string AddedText { get; } = AdminDisplayFormat.AddedDate(track.CreatedAt);

        public string DurationText { get; } = DurationFormatter.TotalMinutesClock(track.Duration);

        public string OwnerMetaText => UiTextFormatter.Format(UiText.TrailingCommaFormat, Owner);

        public string StatusMetaText => UiTextFormatter.Format(UiText.TrailingCommaFormat, StatusText);

        public string EditLabel { get; } = AdminDisplayFormat.EditLabel(track.Title);

        public string DeleteLabel { get; } = AdminDisplayFormat.DeleteLabel(track.Title);

        public string ActionLabel { get; } = AdminDisplayFormat.PlayLabel(track.Title);

        public CoverSource Cover { get; } = cover;
    }
}
