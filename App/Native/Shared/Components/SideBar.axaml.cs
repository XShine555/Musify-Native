using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Native.Core.Services.Navigation;

namespace Native.Shared.Components
{
    public partial class SideBar : UserControl
    {
        NativeRoute _activePage = NativeRoute.Home;

        public event Action<NativeRoute>? PageRequested;

        public SideBar()
        {
            InitializeComponent();
            Loaded += (_, _) => SetActivePage(_activePage);
        }

        public void SetActivePage(NativeRoute page)
        {
            page = page switch
            {
                NativeRoute.AlbumEditor => NativeRoute.Albums,
                NativeRoute.Upload or NativeRoute.TrackEditor => NativeRoute.Music,
                NativeRoute.Search => NativeRoute.Explore,
                NativeRoute.PlaylistEditor => NativeRoute.Library,
                _ => page
            };

            _activePage = page;

            foreach (var button in NavigationStack.GetVisualDescendants().OfType<Button>())
            {
                var isActive = (button.Tag as NativeRoute?) == page;
                button.Classes.Set("active", isActive);

                var icon = button.GetVisualDescendants().OfType<NavigationIcon>().FirstOrDefault();
                if (icon != null)
                    icon.IsActive = isActive;
            }
        }

        void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var destination = (sender as Button)?.Tag as NativeRoute?;
            if (destination != null)
            {
                PageRequested?.Invoke(destination.Value);
            }
        }

        void OnPlaylistClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var collection = (sender as Button)?.Tag as Native.Core.ViewModels.CollectionViewModel;
            if (collection != null)
            {
                collection.OpenCommand.Execute(null);
            }
        }
    }
}
