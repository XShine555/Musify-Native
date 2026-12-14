using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Shared.Components
{
    public partial class SideBar : UserControl
    {
        public const double ExpandedWidth = 272;

        public const double CollapsedWidth = 88;

        public const string CollapsedClass = "collapsed";

        NativeRoute _activePage = NativeRoute.Home;

        public event Action<NativeRoute>? PageRequested;

        public event Action<bool>? CollapsedChanged;

        public SideBar()
        {
            InitializeComponent();
            Width = ExpandedWidth;
            ApplyCollapsedState(isCollapsed: false);
            Loaded += (_, _) => SetActivePage(_activePage);
            DataContextChanged += OnDataContextChanged;
        }

        public void SetActivePage(NativeRoute page)
        {
            _activePage = page;

            var isAdministration = page.IsAdministration();
            AppLinks.IsVisible = !isAdministration;
            AdminLinks.IsVisible = isAdministration;
            SideBarTitle.Text = isAdministration ? UiText.Administration : UiText.YourLibrary;
            UpdateAdministrationLink();

            foreach (var button in this.GetVisualDescendants().OfType<Button>())
                SetActiveButton(button);
        }

        void ApplyCollapsedState(bool isCollapsed)
        {
            Classes.Set(CollapsedClass, isCollapsed);
            Width = isCollapsed ? CollapsedWidth : ExpandedWidth;
            CollapseIcon.Kind = isCollapsed ? "SidebarExpand" : "SidebarCollapse";

            var label = isCollapsed ? UiText.ExpandSidebar : UiText.CollapseSidebar;
            ToolTip.SetTip(CollapseButton, label);
            Avalonia.Automation.AutomationProperties.SetName(CollapseButton, label);
        }

        void UpdateAdministrationLink() =>
            AdministrationLink.IsVisible = !_activePage.IsAdministration()
                && DataContext is MusifyViewModel viewModel
                && viewModel.IsAdministrator;

        void SetActiveButton(Button button)
        {
            // The open playlist is not highlighted, and the way out of administration is never the current page.
            var isActive = button != BackToAppLink
                && button.Tag is NativeRoute route
                && route == ActiveLink(_activePage);
            button.Classes.Set("active", isActive);
        }

        static NativeRoute ActiveLink(NativeRoute page) => page switch
        {
            NativeRoute.AlbumEditor => NativeRoute.Albums,
            NativeRoute.Upload => NativeRoute.Music,
            NativeRoute.TrackEditor => NativeRoute.Music,
            NativeRoute.PlaylistEditor => NativeRoute.Library,
            _ => page
        };

        void OnDataContextChanged(object? sender, EventArgs eventArgs)
        {
            if (DataContext is MusifyViewModel viewModel)
            {
                viewModel.PropertyChanged += (_, change) =>
                {
                    if (change.PropertyName == nameof(MusifyViewModel.IsAdministrator))
                        UpdateAdministrationLink();
                };
            }

            UpdateAdministrationLink();
        }

        public void RestoreCollapsedState(bool isCollapsed) => ApplyCollapsedState(isCollapsed);

        void OnCollapseClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var isCollapsed = !Classes.Contains(CollapsedClass);
            ApplyCollapsedState(isCollapsed);
            CollapsedChanged?.Invoke(isCollapsed);
        }

        void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is NativeRoute destination)
            {
                PageRequested?.Invoke(destination);
            }
        }

        void OnPlaylistClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is CollectionViewModel collection)
            {
                collection.OpenCommand.Execute(null);
            }
        }
    }
}
