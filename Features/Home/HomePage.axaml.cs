using Avalonia.Controls;
using Avalonia.VisualTree;
using System.Collections.Specialized;
using Native.Core.Features.Home;

namespace Native.Features.Home;

public partial class HomePage : UserControl
{
    private HomeViewModel? _viewModel;

    public HomePage()
    {
        InitializeComponent();
        SizeChanged += (_, eventArgs) => UpdateLayoutForWidth(eventArgs.NewSize.Width);
        DataContextChanged += (_, _) => BindViewModel();
        RecentItems.LayoutUpdated += (_, _) => UpdateRecentLayout();
        MixItems.LayoutUpdated += (_, _) => UpdateCollectionLayout(MixItems, isMix: true);
        PlaylistItems.LayoutUpdated += (_, _) => UpdateCollectionLayout(PlaylistItems, isMix: false);
        HeroIntroduction.LayoutUpdated += (_, _) =>
        {
            var children = HeroIntroduction.Children.Where(child => child.IsVisible).ToArray();
            var contentHeight = children.Sum(child => child.Bounds.Height + child.Margin.Top + child.Margin.Bottom) + Math.Max(0, children.Length - 1) * HeroIntroduction.Spacing;
            var offset = _viewModel?.HasHomeContent == true ? Math.Min(0, (HeroGrid.Bounds.Height - contentHeight) / 2) : 0;
            if (HeroIntroduction.RenderTransform is not Avalonia.Media.TranslateTransform transform || Math.Abs(transform.Y - offset) > 0.1)
                HeroIntroduction.RenderTransform = new Avalonia.Media.TranslateTransform(0, offset);
        };
        AttachedToVisualTree += (_, _) =>
        {
            BindViewModel();
            UpdateLayoutForWidth(Bounds.Width);
        };
        DetachedFromVisualTree += (_, _) =>
        {
            UnbindViewModel();
        };
    }

    private void BindViewModel()
    {
        UnbindViewModel();
        _viewModel = DataContext as HomeViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Mixes.CollectionChanged += OnCollectionsChanged;
            _viewModel.HomePlaylists.CollectionChanged += OnCollectionsChanged;
        }
        UpdateLayoutForWidth(Bounds.Width);
    }

    private void UnbindViewModel()
    {
        if (_viewModel is null) return;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.Mixes.CollectionChanged -= OnCollectionsChanged;
        _viewModel.HomePlaylists.CollectionChanged -= OnCollectionsChanged;
        _viewModel = null;
    }

    private void OnCollectionsChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => UpdateShelves();

    private void UpdateShelves()
    {
        MixShelf.IsVisible = _viewModel?.Mixes.Count > 0;
        PlaylistShelf.IsVisible = _viewModel?.HasHomePlaylists == true;
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(HomeViewModel.HasListeningStats) or nameof(HomeViewModel.HasHomeContent))
            UpdateLayoutForWidth(Bounds.Width);
    }

    private void UpdateLayoutForWidth(double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isCompact = applicationWidth <= 600;
        var isTablet = applicationWidth is > 600 and <= 1024;
        var responsive = applicationWidth <= 1024;
        HeroSection.Classes.Set("responsive", responsive);
        HomeEmpty.Classes.Set("responsive", responsive);
        PageContent.Spacing = responsive ? 32 : 16;
        PageContent.Margin = isCompact ? new Avalonia.Thickness(24, 16, 24, 24)
            : isTablet ? new Avalonia.Thickness(32, 26, 32, 24)
            : new Avalonia.Thickness(24);
        HeroSection.IsVisible = !isCompact || _viewModel?.HasHomeContent != true;
        HeroIntroduction.VerticalAlignment = _viewModel?.HasHomeContent == true
            ? Avalonia.Layout.VerticalAlignment.Center : Avalonia.Layout.VerticalAlignment.Top;
        var anonymous = _viewModel?.IsAnonymousHome == true;
        HeroSection.Height = anonymous && responsive ? 254 : 242;
        HomeEmpty.Padding = new Avalonia.Thickness(responsive ? 24 : 48);
        // A fixed minimum height would push the empty state past the viewport and make Home scroll for no content.
        HomeEmptyContent.ContentSized = true;
        HomeEmptyContent.Centered = !responsive;
        HomeEmptyContent.TitleFontSize = responsive ? 20 : 22;
        HomeEmptyContent.Gap = responsive ? 16 : 20;
        HomeEmptyContent.ActionHeight = responsive ? 48 : 40;
        HomeEmptyContent.Title = anonymous ? "No podemos guardar tus gustos" : "You haven't explored anything yet.";
        HomeEmptyContent.Description = anonymous
            ? "No tienes una cuenta. Inicia sesión para guardar tus gustos y recibir recomendaciones personalizadas."
            : "Discover new music and find something you'll love.";
        HomeEmptyContent.ActionLabel = anonymous ? "Iniciar sesión" : "Explore music";
        HomeEmptyContent.ActionCommand = anonymous ? _viewModel?.SignInCommand : _viewModel?.ExploreCommand;
        UpdateShelves();
        ListeningStats.IsVisible = applicationWidth > 600;
        HeroGrid.ColumnDefinitions[1].Width = ListeningStats.IsVisible ? new GridLength(320) : new GridLength(0);
        HeroGrid.ColumnSpacing = ListeningStats.IsVisible ? 32 : 0;
        UpdateRecentLayout();
    }

    private void UpdateRecentLayout()
    {
        if (RecentItems.ItemsPanelRoot is not WrapPanel panel || Bounds.Width <= 0) return;
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width;
        var responsive = applicationWidth <= 1024;
        var available = Math.Max(0, Bounds.Width - PageContent.Margin.Left - PageContent.Margin.Right);
        var columns = Math.Max(1, Math.Floor((available + 16) / 296));
        var itemWidth = responsive ? (available + 16) / columns : 405;
        RecentItems.Width = available + 16;
        panel.ItemWidth = itemWidth;
        panel.ItemHeight = responsive ? 88 : 104;
        foreach (var button in RecentItems.GetVisualDescendants().OfType<Button>())
        {
            button.Classes.Set("compact", responsive);
            button.Width = itemWidth - 16;
        }
        foreach (var grid in RecentItems.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Classes.Contains("recent-identity")))
            grid.ColumnDefinitions[0].Width = new GridLength(responsive ? 48 : 64);
        foreach (var cover in RecentItems.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("recent-cover")))
            cover.Width = cover.Height = responsive ? 48 : 64;
    }

    private void UpdateCollectionLayout(ItemsControl items, bool isMix)
    {
        if (items.ItemsPanelRoot is not WrapPanel panel || Bounds.Width <= 0) return;
        var width = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width;
        var available = Math.Max(0, Bounds.Width - PageContent.Margin.Left - PageContent.Margin.Right);
        var compact = width <= 767;
        var responsive = width <= 1024;
        var gap = responsive ? 16 : 12;
        var columns = compact ? 2 : Math.Max(1, Math.Floor((available + gap) / (205 + gap)));
        var cardWidth = responsive ? (available - gap * (columns - 1)) / columns : 205;
        var height = compact ? (isMix ? 250 : 218) : 258;
        items.Width = available + gap;
        panel.ItemWidth = cardWidth + gap;
        panel.ItemHeight = height + 16;
        foreach (var button in items.GetVisualDescendants().OfType<Button>())
        {
            button.Width = cardWidth;
            button.Height = height;
            button.Margin = new Avalonia.Thickness(0, 0, gap, 16);
            button.Classes.Set("compact", responsive);
        }
        foreach (var cover in items.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("collection-shelf-cover")))
        {
            cover.Width = cover.Height = compact ? cardWidth - 20 : 185;
            foreach (var artwork in cover.GetVisualDescendants().OfType<Native.Shared.Components.ArtworkImage>())
                artwork.Width = artwork.Height = cover.Width;
        }
    }
}
