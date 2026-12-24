using Avalonia.Controls;
using Avalonia.Media;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Music;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Shell
{
    public partial class MainView
    {
        void RequestNavigation(NativeRoute route)
        {
            if (route == _navigation.CurrentRoute)
                return;

            _navigation.Navigate(route, recordHistory: true);
        }

        void RenderRoute(NativeRoute pageRoute)
        {
            CloseNowPlaying();
            UpdateWindowTitle();

            var closedDialog = CloseRouteDialog();
            if (PageViewFactory.IsDialog(pageRoute))
            {
                ShowRouteDialog(pageRoute);
                return;
            }

            if (pageRoute == NativeRoute.Queue && !ViewportClasses.IsWide(RootGrid))
            {
                RootGrid.Classes.Set(QueuePageClass, true);
                return;
            }

            RootGrid.Classes.Set(QueuePageClass, false);
            TopBar.SetPage(pageRoute);

            if (pageRoute == NativeRoute.Music && closedDialog is TrackEditorPage && PageHost.Content is MusicPage)
            {
                NavigationBar.SetActivePage(pageRoute);
                DesktopNavigation.SetActivePage(pageRoute);
                return;
            }

            ApplyPageTransition(pageRoute);
            ShowPage(_pageViews.Create(pageRoute));

            NavigationBar.SetActivePage(pageRoute);
            DesktopNavigation.SetActivePage(pageRoute);
        }

        void ShowRouteDialog(NativeRoute route)
        {
            _routeDialog = _pageViews.Create(route);
            _dialogs.Show(_routeDialog, _routeDialogOverlay, DialogSize.FullPageOnPhone);
        }

        Control? CloseRouteDialog()
        {
            var closed = _routeDialog;
            _routeDialog = null;
            if (closed == null)
                return null;

            _dialogs.Close(closed);
            if (closed is IDisposable disposable)
                disposable.Dispose();

            return closed;
        }

        void LeaveRouteDialog()
        {
            CloseRouteDialog();
            if (PageViewFactory.IsDialog(_navigation.CurrentRoute))
                _navigation.GoBack();
        }

        void ApplyPageTransition(NativeRoute pageRoute)
        {
            var isBack = _navigation.LastDirection == NavigationDirection.Back;

            PageHost.IsTransitionReversed = isBack;
            PageHost.PageTransition = !isBack && IsTopLevelRoute(pageRoute) ? _topLevelTransition : _detailTransition;
        }

        static bool IsTopLevelRoute(NativeRoute route) =>
            route == NativeRoute.Home
            || route == NativeRoute.Search
            || route == NativeRoute.Library
            || route == NativeRoute.Albums
            || route.IsAdministration();

        void ShowPage(Control page)
        {
            PageHost.Content = page;
            TopBar.SetPageSubtitle(page.DataContext is IPageSubtitle subtitle ? subtitle : null);
        }

        void OnDialogsChanged()
        {
            foreach (var control in new Control[] { Workspace, DesktopNavigation, NavigationBar, TopBar, PlayerBar })
            {
                control.IsHitTestVisible = !_dialogs.IsOpen;
                control.Effect = _dialogs.IsOpen ? new BlurEffect { Radius = 3 } : null;
            }

            ApplySystemBarColor();
        }
    }
}
