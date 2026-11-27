using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin
{
    public sealed class AdminAlbumRow(AdminAlbum album, CoverSource cover)
    {
        public AdminAlbum Album { get; } = album;

        public string Title => Album.Title;

        public string Owner => Album.OwnerName;

        public string SongCountText { get; } = AdminFormat.Count(album.TrackCount);

        public string CompactMetaText { get; } = $"{album.OwnerName}, {AdminFormat.SongCount(album.TrackCount)}";

        public string EditLabel { get; } = AdminFormat.EditLabel(album.Title);

        public string DeleteLabel { get; } = AdminFormat.DeleteLabel(album.Title);

        public string ActionLabel { get; } = AdminFormat.OpenLabel(album.Title);

        public CoverSource Cover { get; } = cover;
    }
}
