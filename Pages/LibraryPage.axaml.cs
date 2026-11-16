using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Native.Shared.Components;
using Native.Core.Services;

namespace Native.Pages;

public partial class LibraryPage : UserControl
{
    private Native.Core.ViewModels.MusifyViewModel? _viewModel;
    public event Action<NativeRoute>? PageRequested;

    public LibraryPage()
    {
        InitializeComponent();
        SizeChanged += (_, eventArgs) => UpdateResponsiveLayout(eventArgs.NewSize.Width);
        PlaylistGallery.LayoutUpdated += (_, _) => ApplyGallerySizing(Bounds.Width);
        AttachedToVisualTree += (_, _) => UpdateResponsiveLayout(Bounds.Width);
        DataContextChanged += (_, _) => BindViewModel();
        AttachedToVisualTree += (_, _) => BindViewModel();
        DetachedFromVisualTree += (_, _) =>
        {
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = null;
        };
    }

    private void UpdateResponsiveLayout(double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isCompact = applicationWidth <= 1024;
        PageContent.Margin = isCompact ? new Avalonia.Thickness(24, 16, 24, 24) : new Avalonia.Thickness(24);
        PageContent.Spacing = 16;
        MobileCreate.Margin = new Avalonia.Thickness(0, 0, 24, isCompact ? 40 : 16);
        MobileShortcuts.IsVisible = isCompact;
        var contentWidth = PageContent.Bounds.Width > 0 ? PageContent.Bounds.Width : width;
        var shortcutColumns = applicationWidth >= 768
            ? Math.Clamp((int)Math.Floor((contentWidth + 8) / 158), 2, 4)
            : 2;
        MobileShortcuts.Columns = shortcutColumns;
        MobileShortcuts.Rows = (4 + shortcutColumns - 1) / shortcutColumns;
        if (isCompact && !Classes.Contains("compact")) Classes.Add("compact");
        if (!isCompact) Classes.Remove("compact");
        MobileCreate.IsVisible = isCompact && DataContext is Native.Core.ViewModels.MusifyViewModel { HasPlaylists: true };
        CreateAction.IsVisible = !isCompact && DataContext is Native.Core.ViewModels.MusifyViewModel { HasPlaylists: true };
        ApplyGallerySizing(width);
    }

    private void BindViewModel()
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = DataContext as Native.Core.ViewModels.MusifyViewModel;
        if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        UpdateResponsiveLayout(Bounds.Width);
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(Native.Core.ViewModels.MusifyViewModel.HasPlaylists))
            UpdateResponsiveLayout(Bounds.Width);
    }

    private void OnShortcutClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is Button { Tag: NativeRoute page })
            PageRequested?.Invoke(page);
    }

    private void ApplyGallerySizing(double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isDesktop = applicationWidth > 1024;
        var isTablet = applicationWidth is > 767 and <= 1024;
        var isPhone = applicationWidth <= 767;
        var contentWidth = PageContent.Bounds.Width > 0 ? PageContent.Bounds.Width : width;
        var columnCount = isTablet
            ? Math.Max(1, (int)Math.Floor((contentWidth + 16) / 216))
            : isPhone ? 2 : 1;
        var galleryPanelKey = isDesktop ? "PlaylistDesktopPanel" : "PlaylistPhonePanel";
        if (PlaylistGallery.ItemsPanel != Resources[galleryPanelKey])
        {
            PlaylistGallery.ItemsPanel = (ITemplate<Panel?>)Resources[galleryPanelKey]!;
        }

        PlaylistGalleryScroll.HorizontalScrollBarVisibility = isDesktop
            ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
            : Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
        var cardWidth = isDesktop
            ? 205
            : isTablet
                ? (contentWidth - ((columnCount - 1) * 16)) / columnCount
                : isPhone ? (contentWidth - 16) / 2 : 205;
        var playlistCards = PageContent.GetVisualDescendants().OfType<Button>()
            .Where(button => button.Classes.Contains("library-gallery-card")).ToArray();
        var cardIndex = 0;
        foreach (var card in playlistCards)
        {
            card.Width = cardWidth;
            card.Classes.Set("compact", isPhone);
            var isLastColumn = cardIndex % columnCount == columnCount - 1;
            card.Margin = isTablet || isPhone
                ? new Avalonia.Thickness(0, 0, isLastColumn ? 0 : 16, 16)
                : new Avalonia.Thickness(0, 0, 16, 16);
            card.Height = isTablet ? double.NaN : isPhone ? 240 : 282;
            card.MinHeight = isTablet ? 0 : isPhone ? 240 : 282;
            cardIndex++;
            foreach (var cover in card.GetVisualDescendants().OfType<Border>()
                         .Where(border => border.Classes.Contains("library-gallery-cover")))
            {
                var coverSize = isDesktop ? 185 : cardWidth - 20;
                cover.Width = coverSize;
                cover.Height = coverSize;
                foreach (var artwork in cover.GetVisualDescendants().OfType<ArtworkImage>())
                {
                    artwork.Width = coverSize;
                    artwork.Height = coverSize;
                }
            }
        }
    }
}
