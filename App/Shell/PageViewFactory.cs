using Avalonia.Controls;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Pages.Admin.Activity;
using Musify.Native.Pages.Admin.Albums;
using Musify.Native.Pages.Admin.Overview;
using Musify.Native.Pages.Admin.Playlists;
using Musify.Native.Pages.Admin.Songs;
using Musify.Native.Pages.Admin.Users;
using Musify.Native.Pages.Albums;
using Musify.Native.Pages.Collections;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Favorites;
using Musify.Native.Pages.Home;
using Musify.Native.Pages.Library;
using Musify.Native.Pages.Music;
using Musify.Native.Pages.Profile;
using Musify.Native.Pages.Search;
using Musify.Native.Shared.Components.PlayBack;

namespace Musify.Native.Shell
{
    // The one place that maps a route to the view that shows it. The view model comes from Core, so no view builds one.
    public sealed class PageViewFactory
    {
        readonly IPageViewModels _viewModels;

        readonly Dictionary<NativeRoute, Func<Control>> _views;

        public PageViewFactory(
            IPageViewModels viewModels,
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors)
        {
            _viewModels = viewModels;
            _views = new Dictionary<NativeRoute, Func<Control>>
            {
                [NativeRoute.Home] = () => new HomePage(),
                [NativeRoute.Search] = () => new SearchPage(),
                [NativeRoute.Albums] = () => new AlbumsPage(background),
                [NativeRoute.Library] = () => new LibraryPage(),
                [NativeRoute.Favorites] = () => new FavoritesPage(),
                [NativeRoute.Music] = () => new MusicPage(),
                [NativeRoute.Upload] = () => new UploadPage(filePicker, background, errors),
                [NativeRoute.PlaylistEditor] = () => new PlaylistEditorPage(filePicker, background, errors),
                [NativeRoute.AlbumEditor] = () => new AlbumEditorPage(filePicker, background, errors),
                [NativeRoute.TrackEditor] = () => new TrackEditorPage(filePicker, background, errors),
                [NativeRoute.Collection] = () => new CollectionDetailPage(background),
                [NativeRoute.Queue] = () => new QueuePanel(),
                [NativeRoute.UserProfile] = () => new UserProfilePage(),
                [NativeRoute.AdminOverview] = () => new AdminOverviewPage(),
                [NativeRoute.AdminSongs] = () => new AdminSongsPage(),
                [NativeRoute.AdminPlaylists] = () => new AdminPlaylistsPage(),
                [NativeRoute.AdminAlbums] = () => new AdminAlbumsPage(),
                [NativeRoute.AdminUsers] = () => new AdminUsersPage(),
                [NativeRoute.AdminActivity] = () => new AdminActivityPage()
            };
        }

        public Control Create(NativeRoute route)
        {
            if (!_views.TryGetValue(route, out var createView))
                throw new ArgumentOutOfRangeException(nameof(route), route, "The route has no page.");

            var page = createView();
            page.DataContext = _viewModels.Create(route);

            return page;
        }

        // For a route whose page the caller handles as its own type. A mismatch is a mistake in the route table.
        public TView Create<TView>(NativeRoute route) where TView : Control => (TView)Create(route);
    }
}
