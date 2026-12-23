using System.ComponentModel;
using Avalonia.Controls;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Shell
{
    public partial class MainView
    {
        void OnWindowTitleChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PlayerViewModel.CurrentTrack) && NowPlayingHost.Content != null)
                UpdateWindowTitle();
        }

        void UpdateWindowTitle()
        {
            if (TopLevel.GetTopLevel(this) is not Window window)
                return;

            var query = _viewModel.Search.Query.Trim();
            var page = _navigation.CurrentRoute switch
            {
                NativeRoute.Home => null,
                NativeRoute.Search => query.Length == 0
                    ? UiText.Search
                    : UiTextFormatter.Format(UiText.QueryWindowTitleFormat, query, UiText.Search),
                NativeRoute.Albums => UiText.Albums,
                NativeRoute.Library => UiText.YourLibrary,
                NativeRoute.Favorites => UiText.Favorites,
                NativeRoute.Music => UiText.Music,
                NativeRoute.Upload => UiText.UploadSongs,
                NativeRoute.PlaylistEditor => _viewModel.Library.Editor.Playlist.DialogTitle,
                NativeRoute.AlbumEditor => UiText.AlbumDetails,
                NativeRoute.TrackEditor => UiText.EditSong,
                NativeRoute.Collection => _viewModel.Library.SelectedCollection?.Title,
                NativeRoute.Queue => UiText.Queue,
                NativeRoute.Notifications => UiText.Notifications,
                NativeRoute.Account => UiText.SignIn,
                NativeRoute.UserProfile => _viewModel.Profile.ProfileUser?.Name,
                _ => null
            };

            if (NowPlayingHost.Content != null)
            {
                var track = _viewModel.Player.CurrentTrack;
                page = track == null
                    ? UiText.NowPlaying
                    : string.IsNullOrWhiteSpace(track.ArtistName)
                        ? track.Title
                        : UiTextFormatter.Format(UiText.MetadataPairFormat, track.Title, track.ArtistName);
            }

            window.Title = string.IsNullOrWhiteSpace(page)
                ? UiText.Musify
                : UiTextFormatter.Format(UiText.WindowTitleFormat, page, UiText.Musify);
        }
    }
}
