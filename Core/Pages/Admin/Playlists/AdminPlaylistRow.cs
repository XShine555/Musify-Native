using Musify.Native.Core.Api;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Lists;

namespace Musify.Native.Core.Pages.Admin.Playlists
{
    public sealed class AdminPlaylistRow(AdminPlaylist playlist, CoverSource cover)
    {
        public AdminPlaylist Playlist { get; } = playlist;

        public string Name => Playlist.Name;

        public string Owner => Playlist.OwnerName;

        public string SongCountText { get; } = AdminDisplayFormat.Count(playlist.TrackCount);

        public string VisibilityText { get; } = AdminDisplayFormat.Visibility(playlist.Visibility);

        public string CompactMetaText { get; } =
            UiTextFormatter.Format(
                UiText.CommaSeparatedTripleFormat,
                playlist.OwnerName,
                AdminDisplayFormat.SongCount(playlist.TrackCount),
                AdminDisplayFormat.Visibility(playlist.Visibility));

        public string EditLabel { get; } = AdminDisplayFormat.EditLabel(playlist.Name);

        public string DeleteLabel { get; } = AdminDisplayFormat.DeleteLabel(playlist.Name);

        public string ActionLabel { get; } = AdminDisplayFormat.OpenLabel(playlist.Name);

        public CoverSource Cover { get; } = cover;
    }
}
