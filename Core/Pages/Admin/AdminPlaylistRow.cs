using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin
{
    public sealed class AdminPlaylistRow(AdminPlaylist playlist, CoverSource cover)
    {
        public AdminPlaylist Playlist { get; } = playlist;

        public string Name => Playlist.Name;

        public string Owner => Playlist.OwnerName;

        public string SongCountText { get; } = AdminFormat.Count(playlist.TrackCount);

        public string VisibilityText { get; } = AdminFormat.Visibility(playlist.Visibility);

        public string CompactMetaText { get; } =
            $"{playlist.OwnerName}, {AdminFormat.SongCount(playlist.TrackCount)}, {AdminFormat.Visibility(playlist.Visibility)}";

        public string EditLabel { get; } = AdminFormat.EditLabel(playlist.Name);

        public string DeleteLabel { get; } = AdminFormat.DeleteLabel(playlist.Name);

        public string ActionLabel { get; } = AdminFormat.OpenLabel(playlist.Name);

        public CoverSource Cover { get; } = cover;
    }
}
