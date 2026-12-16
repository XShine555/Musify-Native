using Musify.Native.Core.Api;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin
{
    public sealed class AdminAlbumRow(AdminAlbum album, CoverSource cover)
    {
        public AdminAlbum Album { get; } = album;

        public string Title => Album.Title;

        public string Owner => Album.OwnerName;

        public string SongCountText { get; } = AdminDisplayFormat.Count(album.TrackCount);

        public string CompactMetaText { get; } = UiTextFormatter.Format(
            UiText.CommaSeparatedPairFormat,
            album.OwnerName,
            AdminDisplayFormat.SongCount(album.TrackCount));

        public string EditLabel { get; } = AdminDisplayFormat.EditLabel(album.Title);

        public string DeleteLabel { get; } = AdminDisplayFormat.DeleteLabel(album.Title);

        public string ActionLabel { get; } = AdminDisplayFormat.OpenLabel(album.Title);

        public CoverSource Cover { get; } = cover;
    }
}
