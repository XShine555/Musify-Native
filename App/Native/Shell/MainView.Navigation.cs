using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Native.App;
using Native.Core.Features.Collections;
using Native.Core.Features.Editors;
using Native.Core.Features.Player;
using Native.Core.Features.Profile;
using Native.Core.PlayBack;
using Native.Core.Services.Navigation;
using Native.Core.ViewModels;
using Native.Features.Albums;
using Native.Features.Collections;
using Native.Features.Editors;
using Native.Features.Explore;
using Native.Features.Favorites;
using Native.Features.Home;
using Native.Features.Library;
using Native.Features.Music;
using Native.Features.Profile;
using Native.Features.Search;
using Native.PlayBack;
using Native.Shared.Components;

namespace Native.Shell
{
    /// <summary>
    /// Route rendering: page creation, page hosts, dialog and navigation guard. Kept apart from the layout state in
    /// <c>MainView.axaml.cs</c>.
    /// </summary>
    public partial class MainView
    {
        bool CanNavigate(NativeRoute route)
        {
            var uploadPage = PageHost.Content as UploadPage;

            var isUploadBusy = _viewModel.IsSignedIn
                && _navigation.CurrentRoute == NativeRoute.Upload
                && uploadPage != null
                && uploadPage.Batch?.IsBusy == true;

            return (DialogHost.Content as ConfirmationPanel) == null && !isUploadBusy;
        }

        void RequestNavigation(NativeRoute route) => _navigation.Navigate(route, recordHistory: true);

        void OnNavigationRequested(NativeRoute route)
        {
            if (route == NativeRoute.Account)
            {
                var userId = _viewModel.CurrentAccountId;
                if (userId != null)
                    _ = _viewModel.Profile.LoadUserProfileAsync(userId, cancellationToken: CancellationToken.None);
                else
                    _ = _viewModel.SignInCommand.ExecuteAsync();
                return;
            }

            RenderRoute(route);
        }

        void RenderRoute(NativeRoute pageRoute)
        {
            CloseNowPlaying();

            var previousTrackEditor = _activeTrackEditor;
            if (previousTrackEditor != null)
            {
                var musicPage = PageHost.Content as MusicPage;
                if (musicPage != null)
                    musicPage.UnmountInlineEditor(previousTrackEditor);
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
                DialogHost.Content = new PlaylistEditorPage
                {
                    FilePickerService = _composition.FilePickerService,
                    DataContext = _viewModel.Library
                };
                DialogHost.IsVisible = true;
                SetDialogBackgroundState(isOpen: true);
                return;
            }

            DialogHost.IsVisible = false;
            DialogHost.Content = null;
            SetDialogBackgroundState(isOpen: false);

            if (pageRoute == NativeRoute.TrackEditor)
            {
                var editor = new TrackEditorPage
                {
                    FilePickerService = _composition.FilePickerService,
                    DataContext = _viewModel.Library
                };
                _activeTrackEditor = editor;

                var musicPage = PageHost.Content as MusicPage;
                if (Bounds.Width > 1024 && musicPage != null && musicPage.MountInlineEditor(editor))
                {
                    TrackEditorHost.Content = null;
                    TrackEditorHost.IsVisible = false;
                }
                else
                {
                    editor.SetInlineDesktopMode(isInline: false);
                    TrackEditorHost.Content = editor;
                    TrackEditorHost.IsVisible = true;
                }

                UpdateLayoutMode();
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

            Control page = pageRoute switch
            {
                NativeRoute.Search => new SearchPage(),
                NativeRoute.Explore => new ExplorePage(),
                NativeRoute.Albums => new AlbumsPage(),
                NativeRoute.Library => new LibraryPage(),
                NativeRoute.Favorites => new FavoritesPage(),
                NativeRoute.Music => new MusicPage(),
                NativeRoute.Upload => new UploadPage { FilePickerService = _composition.FilePickerService },
                NativeRoute.AlbumEditor => new AlbumEditorPage { FilePickerService = _composition.FilePickerService },
                NativeRoute.Collection => new CollectionDetailPage(),
                NativeRoute.Queue => new QueuePanel(),
                NativeRoute.UserProfile => new UserProfilePage(),
                _ => new HomePage()
            };
            page.DataContext = page switch
            {
                UserProfilePage => new UserProfilePageViewModel(_viewModel.Profile),
                CollectionDetailPage => new CollectionDetailViewModel(
                    _viewModel.Library,
                    _viewModel.ExploreTracks,
                    _viewModel.ExploreCommand),
                HomePage => _viewModel.Home,
                UploadPage => new UploadViewModel(_viewModel.Library),
                LibraryPage or AlbumEditorPage or PlaylistEditorPage or TrackEditorPage => _viewModel.Library,
                _ => _viewModel
            };

            PageHost.Content = page;

            var uploadPage = page as UploadPage;
            if (uploadPage != null)
                uploadPage.EditorVisibilityChanged += UpdateLayoutMode;

            var queuePage = page as QueuePanel;
            if (queuePage != null)
            {
                queuePage.CloseRequested += CloseQueuePage;
            }

            var explorePage = page as ExplorePage;
            if (explorePage != null)
            {
                explorePage.GenreSelected += genre =>
                {
                    _viewModel.Search.SelectedGenre = genre;
                    _viewModel.SearchText = string.Empty;
                    _navigation.Navigate(NativeRoute.Search, recordHistory: true);
                    _viewModel.Search.SearchCommand.Execute(null);
                };
            }

            var libraryPage = page as LibraryPage;
            if (libraryPage != null)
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
