using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Musify.Native.App;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Admin;
using Musify.Native.Pages.Albums;
using Musify.Native.Pages.Collections;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Explore;
using Musify.Native.Pages.Favorites;
using Musify.Native.Pages.Home;
using Musify.Native.Pages.Library;
using Musify.Native.Pages.Music;
using Musify.Native.Pages.Profile;
using Musify.Native.Pages.Search;
using Musify.Native.PlayBack;
using Musify.Native.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Shell
{
    public partial class MainView
    {
        bool CanNavigate(NativeRoute route)
        {
            var isUploadBusy = _viewModel.IsSignedIn
                && _navigation.CurrentRoute == NativeRoute.Upload
                && PageHost.Content is UploadPage uploadPage
                && uploadPage.Batch?.IsBusy == true;

            // The administration area is only shown to administrators; the API authorizes every request on its own.
            if (route.IsAdministration() && !_viewModel.IsAdministrator)
                return false;

            return DialogHost.Content is not ConfirmationPanel && !isUploadBusy
                && (!_viewModel.IsSignedIn || _navigation.CurrentRoute != NativeRoute.TrackEditor
                    || !_viewModel.Library.Editor.Track.IsSaving);
        }

        void AttachBackgroundTasks(Control view)
        {
            if (view is IBackgroundTaskView backgroundView)
                backgroundView.AttachBackgroundTasks(_viewModel.Background);
        }

        void RequestNavigation(NativeRoute route)
        {
            // Selecting the page that is already loaded would only reload it.
            if (route == _navigation.CurrentRoute && route != NativeRoute.Account)
                return;

            _navigation.Navigate(route, recordHistory: true);
        }

        void OnNavigationRequested(NativeRoute route)
        {
            if (route == NativeRoute.Account)
            {
                var userId = _viewModel.CurrentAccountId;
                if (userId != null)
                    _viewModel.Background.Run(
                        token => _viewModel.Profile.LoadUserProfileAsync(userId, cancellationToken: token),
                        "Load user profile");
                else
                    _viewModel.SignInCommand.Execute(null);
                return;
            }

            if (route != NativeRoute.UserProfile)
                _viewModel.Profile.InvalidatePendingRequests();

            RenderRoute(route);
        }

        void RenderRoute(NativeRoute pageRoute)
        {
            CloseNowPlaying();
            UpdateWindowTitle();

            var previousTrackEditor = _activeTrackEditor;
            if (previousTrackEditor != null)
            {
                if (ReferenceEquals(TrackEditorHost.Content, previousTrackEditor))
                {
                    TrackEditorHost.IsVisible = false;
                    TrackEditorHost.Content = null;
                }

                _activeTrackEditor = null;
                previousTrackEditor.Dispose();
            }

            if (pageRoute == NativeRoute.PlaylistEditor)
            {
                var playlistEditor = new PlaylistEditorPage
                {
                    FilePickerService = _shellServices.FilePickerService,
                    DataContext = _viewModel.Library
                };
                AttachBackgroundTasks(playlistEditor);
                DialogHost.Content = playlistEditor;
                DialogHost.IsVisible = true;
                SetDialogBackgroundState(isOpen: true);
                return;
            }

            DialogHost.IsVisible = false;
            DialogHost.Content = null;
            UploadDialogHost.Content = null;
            SetDialogBackgroundState(isOpen: false);

            if (pageRoute == NativeRoute.TrackEditor)
            {
                var editor = new TrackEditorPage
                {
                    FilePickerService = _shellServices.FilePickerService,
                    DataContext = _viewModel.Library
                };
                AttachBackgroundTasks(editor);
                _activeTrackEditor = editor;

                SetDialogBackgroundState(isOpen: true);
                TrackEditorHost.Content = editor;
                TrackEditorHost.IsVisible = true;
                return;
            }

            TrackEditorHost.IsVisible = false;
            TrackEditorHost.Content = null;

            if (pageRoute == NativeRoute.Queue && Bounds.Width <= 1024)
            {
                FullscreenQueue.DataContext = _viewModel;
                _isFullScreenQueue = true;
                FullscreenQueue.IsVisible = true;
                UpdateLayoutMode();
                return;
            }

            _isFullScreenQueue = false;
            FullscreenQueue.IsVisible = false;
            TopBar.SetPage(pageRoute);

            if (pageRoute == NativeRoute.Music && previousTrackEditor != null && PageHost.Content is MusicPage)
            {
                NavigationBar.SetActivePage(pageRoute);
                DesktopNavigation.SetActivePage(pageRoute);
                UpdateLayoutMode();
                return;
            }

            Control page = pageRoute switch
            {
                NativeRoute.Search => new SearchPage(),
                NativeRoute.Explore => new ExplorePage(),
                NativeRoute.Albums => new AlbumsPage(),
                NativeRoute.Library => new LibraryPage(),
                NativeRoute.Favorites => new FavoritesPage(),
                NativeRoute.Music => new MusicPage(),
                NativeRoute.Upload => new UploadPage { FilePickerService = _shellServices.FilePickerService },
                NativeRoute.AlbumEditor => new AlbumEditorPage { FilePickerService = _shellServices.FilePickerService },
                NativeRoute.Collection => new CollectionDetailPage(),
                NativeRoute.Queue => new QueuePanel(),
                NativeRoute.UserProfile => new UserProfilePage(),
                NativeRoute.AdminOverview => new AdminOverviewPage(),
                NativeRoute.AdminSongs => new AdminSongsPage(),
                NativeRoute.AdminPlaylists => new AdminPlaylistsPage(),
                NativeRoute.AdminAlbums => new AdminAlbumsPage(),
                NativeRoute.AdminUsers => new AdminUsersPage(),
                NativeRoute.AdminActivity => new AdminActivityPage(),
                _ => new HomePage()
            };

            AttachBackgroundTasks(page);
            page.DataContext = page switch
            {
                UserProfilePage => new UserProfilePageViewModel(_viewModel.Profile),
                CollectionDetailPage => new CollectionDetailViewModel(
                    _viewModel.Library,
                    _viewModel.ExploreTracks,
                    _viewModel.ExploreCommand),
                HomePage => _viewModel.Home,
                UploadPage => new UploadViewModel(_viewModel.Library),
                LibraryPage => _viewModel.Library,
                AlbumEditorPage => _viewModel.Library,
                PlaylistEditorPage => _viewModel.Library,
                TrackEditorPage => _viewModel.Library,
                AdminOverviewPage => _viewModel.Admin.Overview,
                AdminSongsPage => _viewModel.Admin.Songs,
                AdminPlaylistsPage => _viewModel.Admin.Playlists,
                AdminAlbumsPage => _viewModel.Admin.Albums,
                AdminUsersPage => _viewModel.Admin.Users,
                AdminActivityPage => _viewModel.Admin.Activity,
                _ => _viewModel
            };

            PageHost.Content = page;

            if (page.DataContext is UserProfilePageViewModel profilePage)
            {
                profilePage.PropertyChanged += (_, eventArgs) =>
                {
                    if (eventArgs.PropertyName != nameof(UserProfilePageViewModel.ShowAllSongs)
                        || PageHost.Content != page)
                        return;

                    if (profilePage.ShowAllSongs)
                        TopBar.ShowCreatedSongs(profilePage.Profile.ProfileUser?.Name ?? string.Empty);
                    else
                        TopBar.HideCreatedSongs();
                };
            }

            if (page is UploadPage uploadPage)
            {
                UploadDialogHost.Content = uploadPage.TakeDialogLayer();
                uploadPage.EditorVisibilityChanged += () =>
                {
                    if (PageHost.Content != uploadPage)
                        return;

                    SetDialogBackgroundState(uploadPage.HasDialog);
                    UpdateLayoutMode();
                };
            }

            if (page is QueuePanel queuePage)
            {
                queuePage.CloseRequested += CloseQueuePage;
            }

            if (page is ExplorePage explorePage)
            {
                explorePage.GenreSelected += genre =>
                {
                    _viewModel.Search.SelectedGenre = genre;
                    _viewModel.SearchText = string.Empty;
                    _navigation.Navigate(NativeRoute.Search, recordHistory: true);
                    _viewModel.Search.SearchCommand.Execute(null);
                };
            }

            if (page is LibraryPage libraryPage)
            {
                libraryPage.PageRequested += RequestNavigation;
            }

            NavigationBar.SetActivePage(pageRoute);
            DesktopNavigation.SetActivePage(pageRoute);
            UpdateLayoutMode();
        }

        internal void SetDialogBackgroundState(bool isOpen)
        {
            foreach (var control in new Control[] { Workspace, DesktopNavigation, NavigationBar, TopBar, PlayerBar })
            {
                control.IsHitTestVisible = !isOpen;
                control.Effect = isOpen ? new BlurEffect { Radius = 3 } : null;
            }
        }
    }
}
