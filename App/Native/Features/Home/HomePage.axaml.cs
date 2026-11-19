using Avalonia.Controls;
using Avalonia.VisualTree;
using Native.Core.Features.Home;
using Native.Core.Models.Users;

namespace Native.Features.Home
{
    public partial class HomePage : UserControl
    {
        HomeViewModel? _viewModel;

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
                var contentHeight = children.Sum(child => child.Bounds.Height + child.Margin.Top + child.Margin.Bottom)
                    + Math.Max(0, children.Length - 1) * HeroIntroduction.Spacing;

                var offset = _viewModel?.HasHomeContent == true
                    ? Math.Min(0, (HeroGrid.Bounds.Height - contentHeight) / 2)
                    : 0;

                var transform = HeroIntroduction.RenderTransform as Avalonia.Media.TranslateTransform;
                if (transform == null || Math.Abs(transform.Y - offset) > 0.1)
                    HeroIntroduction.RenderTransform = new Avalonia.Media.TranslateTransform(0, offset);
            };

            AttachedToVisualTree += (_, _) =>
            {
                BindViewModel();
                UpdateLayoutForWidth(Bounds.Width);
            };

            DetachedFromVisualTree += (_, _) => UnbindViewModel();
        }

        void BindViewModel()
        {
            UnbindViewModel();
            _viewModel = DataContext as HomeViewModel;

            if (_viewModel != null)
                _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateLayoutForWidth(Bounds.Width);
        }

        void UnbindViewModel()
        {
            if (_viewModel == null)
                return;

            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = null;
        }

        void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            var propertyName = eventArgs.PropertyName;
            if (propertyName == nameof(HomeViewModel.HasListeningStats)
                || propertyName == nameof(HomeViewModel.HasHomeContent))
                UpdateLayoutForWidth(Bounds.Width);
        }

        void UpdateLayoutForWidth(double width)
        {
            var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
            var isCompact = applicationWidth <= 600;
            var isTablet = applicationWidth > 600 && applicationWidth <= 1024;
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

            ListeningStats.IsVisible = applicationWidth > 600;
            HeroGrid.ColumnDefinitions[1].Width = ListeningStats.IsVisible ? new GridLength(320) : new GridLength(0);
            HeroGrid.ColumnSpacing = ListeningStats.IsVisible ? 32 : 0;

            UpdateRecentLayout();
        }

        void UpdateRecentLayout()
        {
            var panel = RecentItems.ItemsPanelRoot as WrapPanel;
            if (panel == null || Bounds.Width <= 0)
                return;

            var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width
                ?? Bounds.Width;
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

            foreach (var grid in RecentItems.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Classes.Contains("recent-identity")))
                grid.ColumnDefinitions[0].Width = new GridLength(responsive ? 48 : 64);

            foreach (var cover in RecentItems.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("recent-cover")))
                cover.Width = cover.Height = responsive ? 48 : 64;
        }

        void UpdateCollectionLayout(ItemsControl items, bool isMix)
        {
            var panel = items.ItemsPanelRoot as WrapPanel;
            if (panel == null || Bounds.Width <= 0)
                return;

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

            foreach (var cover in items.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("collection-shelf-cover")))
            {
                cover.Width = cover.Height = compact ? cardWidth - 20 : 185;
                foreach (var artwork in cover.GetVisualDescendants().OfType<Native.Shared.Components.ArtworkImage>())
                    artwork.Width = artwork.Height = cover.Width;
            }
        }
    }
}
