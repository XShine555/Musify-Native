using System.Globalization;
using System.Text;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Shell
{
    public static class PageSubtitles
    {
        static readonly CompositeFormat _createdSongs = CompositeFormat.Parse(UiText.CreatedSongsSubtitleFormat);

        public static string ForRoute(NativeRoute route) => route switch
        {
            NativeRoute.Home => UiText.YourSoundtrackStartsHere,
            NativeRoute.Search => UiText.SearchSubtitle,
            NativeRoute.Favorites => UiText.FavoritesSubtitle,
            NativeRoute.Albums => UiText.AlbumsSubtitle,
            NativeRoute.AlbumEditor => UiText.AlbumEditorSubtitle,
            NativeRoute.Library => UiText.LibrarySubtitle,
            NativeRoute.Music => UiText.MusicSubtitle,
            NativeRoute.Upload => UiText.UploadSubtitle,
            NativeRoute.UserProfile => UiText.UserProfileSubtitle,
            NativeRoute.Collection => UiText.CollectionSubtitle,
            _ => UiText.YourSoundtrackStartsHere
        };

        public static string ForCollection(CollectionViewModel collection)
        {
            if (collection.Mix != null)
                return UiText.MixSubtitle;

            if (collection.Album != null)
                return UiText.AlbumsSubtitle;

            return UiText.CollectionSubtitle;
        }

        public static string ForCreatedSongs(string creatorName)
        {
            var name = creatorName.Trim();

            return name.Length == 0
                ? UiText.CreatedSongsFallbackSubtitle
                : string.Format(CultureInfo.CurrentCulture, _createdSongs, name);
        }
    }
}
