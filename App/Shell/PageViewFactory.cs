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
using Musify.Native.Pages.Notifications;
using Musify.Native.Pages.Profile;
using Musify.Native.Pages.Search;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.PlayBack;

namespace Musify.Native.Shell
{
    public sealed class PageViewFactory
    {
        readonly IPageViewModels _viewModels;

        readonly INavigationService _navigation;

        readonly Dictionary<NativeRoute, Func<Control>> _views;

        public PageViewFactory(
            IPageViewModels viewModels,
            INavigationService navigation,
            IDialogStack dialogs,
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors)
        {
            _viewModels = viewModels;
            _navigation = navigation;
            _views = new Dictionary<NativeRoute, Func<Control>>
            {
                [NativeRoute.Home] = () => new HomePage(),
                [NativeRoute.Search] = () => new SearchPage(),
                [NativeRoute.Albums] = () => new AlbumsPage(background),
                [NativeRoute.Library] = CreateLibraryPage,
                [NativeRoute.Favorites] = () => new FavoritesPage(),
                [NativeRoute.Music] = () => new MusicPage(),
                [NativeRoute.Upload] = () => new UploadPage(filePicker, background, errors, dialogs),
                [NativeRoute.PlaylistEditor] = () => new PlaylistEditorPage(filePicker, background, errors),
                [NativeRoute.AlbumEditor] = () => new AlbumEditorPage(filePicker, background, errors),
                [NativeRoute.TrackEditor] = () => new TrackEditorPage(filePicker, background, errors),
                [NativeRoute.Collection] = () => new CollectionDetailPage(background),
                [NativeRoute.Queue] = CreateQueuePage,
                [NativeRoute.Notifications] = CreateNotificationsPage,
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

        public static bool IsDialog(NativeRoute route) =>
            route == NativeRoute.PlaylistEditor || route == NativeRoute.TrackEditor;

        LibraryPage CreateLibraryPage()
        {
            var page = new LibraryPage();
            page.PageRequested += route => _navigation.Navigate(route, recordHistory: true);

            return page;
        }

        QueuePanel CreateQueuePage()
        {
            var page = new QueuePanel();
            page.CloseRequested += () => _navigation.GoBackOrHome();

            return page;
        }

        NotificationsPage CreateNotificationsPage()
        {
            var page = new NotificationsPage();
            page.CloseRequested += () => _navigation.GoBackOrHome();

            return page;
        }
    }
}
