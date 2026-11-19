using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Musify.Native.App;
using Musify.Native.Core.Features.Collections;
using Musify.Native.Core.Features.Editors;
using Musify.Native.Core.Features.Player;
using Musify.Native.Core.Features.Profile;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;
using Musify.Native.Features.Albums;
using Musify.Native.Features.Collections;
using Musify.Native.Features.Editors;
using Musify.Native.Features.Explore;
using Musify.Native.Features.Favorites;
using Musify.Native.Features.Home;
using Musify.Native.Features.Library;
using Musify.Native.Features.Music;
using Musify.Native.Features.Profile;
using Musify.Native.Features.Search;
using Musify.Native.PlayBack;
using Musify.Native.Shared.Components;

namespace Musify.Native.Shell
{
    /// <summary>
    /// Route rendering: page creation, page hosts, dialog and navigation guard. Kept apart from the layout state in
    /// <c>MainView.axaml.cs</c>.
    /// </summary>
    public partial class MainView
    {
        bool CanNavigate(NativeRoute route)
        {
            var isUploadBusy = _viewModel.IsSignedIn
                && _navigation.CurrentRoute == NativeRoute.Upload
                && PageHost.Content is UploadPage uploadPage
                && uploadPage.Batch?.IsBusy == true;

            return DialogHost.Content is not ConfirmationPanel && !isUploadBusy;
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
                if (PageHost.Content is MusicPage musicPage)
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

                if (Bounds.Width > 1024 && PageHost.Content is MusicPage musicPage && musicPage.MountInlineEditor(editor))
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

            if (page is UploadPage uploadPage)
                uploadPage.EditorVisibilityChanged += UpdateLayoutMode;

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
