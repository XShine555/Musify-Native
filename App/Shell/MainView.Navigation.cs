using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Media;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Pages.Collections;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Library;
using Musify.Native.Pages.Music;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.Navigation;
using Musify.Native.Shared.Components.PlayBack;

namespace Musify.Native.Shell
{
    public partial class MainView : INavigationGuard
    {
        // A confirmation question must be answered before the user can leave the page. Whether the page may be left
        // for other reasons is decided in Core.
        bool IsConfirmationDialogOpen => DialogHost.Content is ConfirmationPanel;

        public bool CanNavigate(NativeRoute route) => !IsConfirmationDialogOpen;

        void RequestNavigation(NativeRoute route)
        {
            // Selecting the page that is already loaded would only reload it.
            if (route == _navigation.CurrentRoute)
                return;

            _navigation.Navigate(route, recordHistory: true);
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
                DialogHost.Content = _pageViews.Create(pageRoute);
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
                var editor = _pageViews.Create<TrackEditorPage>(pageRoute);
                _activeTrackEditor = editor;

                SetDialogBackgroundState(isOpen: true);
                TrackEditorHost.Content = editor;
                TrackEditorHost.IsVisible = true;
                return;
            }

            TrackEditorHost.IsVisible = false;
            TrackEditorHost.Content = null;

            if (pageRoute == NativeRoute.Queue && !ViewportClasses.IsWide(RootGrid))
            {
                RootGrid.Classes.Set(QueuePageClass, true);
                return;
            }

            RootGrid.Classes.Set(QueuePageClass, false);
            TopBar.SetPage(pageRoute);

            if (pageRoute == NativeRoute.Music && previousTrackEditor != null && PageHost.Content is MusicPage)
            {
                NavigationBar.SetActivePage(pageRoute);
                DesktopNavigation.SetActivePage(pageRoute);
                return;
            }

            ShowPage(_pageViews.Create(pageRoute));

            NavigationBar.SetActivePage(pageRoute);
            DesktopNavigation.SetActivePage(pageRoute);
        }

        void ShowPage(Control page)
        {
            ReleasePage();
            PageHost.Content = page;

            if (page.DataContext is UserProfilePageViewModel profileViewModel)
                profileViewModel.PropertyChanged += OnProfilePagePropertyChanged;

            if (page is UploadPage uploadPage)
            {
                UploadDialogHost.Content = uploadPage.TakeDialogLayer();
                uploadPage.EditorVisibilityChanged += OnUploadEditorVisibilityChanged;
            }

            if (page is QueuePanel queuePage)
                queuePage.CloseRequested += CloseQueuePage;

            if (page is LibraryPage libraryPage)
                libraryPage.PageRequested += RequestNavigation;
        }

        // Undoes what ShowPage subscribed on the page that is shown, so a replaced page no longer reaches the shell.
        void ReleasePage()
        {
            if (PageHost.Content is Control current && current.DataContext is UserProfilePageViewModel profileViewModel)
                profileViewModel.PropertyChanged -= OnProfilePagePropertyChanged;

            if (PageHost.Content is UploadPage uploadPage)
                uploadPage.EditorVisibilityChanged -= OnUploadEditorVisibilityChanged;

            if (PageHost.Content is QueuePanel queuePage)
                queuePage.CloseRequested -= CloseQueuePage;

            if (PageHost.Content is LibraryPage libraryPage)
                libraryPage.PageRequested -= RequestNavigation;
        }

        void OnProfilePagePropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName != nameof(UserProfilePageViewModel.ShowAllSongs)
                || sender is not UserProfilePageViewModel profilePage)
                return;

            if (profilePage.ShowAllSongs)
                TopBar.ShowCreatedSongs(profilePage.Profile.ProfileUser?.Name ?? string.Empty);
            else
                TopBar.HideCreatedSongs();
        }

        void OnUploadEditorVisibilityChanged()
        {
            if (PageHost.Content is not UploadPage uploadPage)
                return;

            SetDialogBackgroundState(uploadPage.HasDialog);
        }

        public void SetDialogBackgroundState(bool isOpen)
        {
            foreach (var control in new Control[] { Workspace, DesktopNavigation, NavigationBar, TopBar, PlayerBar })
            {
                control.IsHitTestVisible = !isOpen;
                control.Effect = isOpen ? new BlurEffect { Radius = 3 } : null;
            }
        }
    }
}
