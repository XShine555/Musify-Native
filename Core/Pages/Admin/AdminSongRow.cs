using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Pages.Admin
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

        public string StatusText => AdminFormat.PublicationStatus(IsPublished);

        public string AddedText { get; } = AdminFormat.AddedDate(track.CreatedAt);

        public string DurationText { get; } = AdminFormat.Duration(track.Duration);

        public string OwnerMetaText => $"{Owner},";

        public string StatusMetaText => $"{StatusText},";

        public string EditLabel { get; } = AdminFormat.EditLabel(track.Title);

        public string DeleteLabel { get; } = AdminFormat.DeleteLabel(track.Title);

        public string ActionLabel { get; } = AdminFormat.PlayLabel(track.Title);

        public CoverSource Cover { get; } = cover;
    }
}
