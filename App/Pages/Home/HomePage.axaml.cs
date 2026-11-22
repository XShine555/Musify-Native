using Avalonia.Controls;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Home
{
    public partial class HomePage : View<HomeViewModel>
    {
        public HomePage()
        {
            InitializeComponent();
            SizeChanged += (_, eventArgs) => UpdateLayoutForWidth(eventArgs.NewSize.Width);
            RecentItems.LayoutUpdated += (_, _) => UpdateRecentLayout();
            MixItems.LayoutUpdated += (_, _) => UpdateCollectionLayout(MixItems, isMix: true);
            PlaylistItems.LayoutUpdated += (_, _) => UpdateCollectionLayout(PlaylistItems, isMix: false);
            AttachedToVisualTree += (_, _) => UpdateLayoutForWidth(Bounds.Width);
        }

        void UpdateLayoutForWidth(double width)
        {
            var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
            var isCompact = applicationWidth <= 600;
            var isTablet = applicationWidth > 600 && applicationWidth <= 1024;
            var responsive = applicationWidth <= 1024;

            HomeEmpty.Classes.Set("responsive", responsive);
            PageContent.Spacing = responsive ? 32 : 16;
            PageContent.Margin = isCompact ? new Avalonia.Thickness(24, 16, 24, 24)
                : isTablet ? new Avalonia.Thickness(32, 26, 32, 24)
                : new Avalonia.Thickness(24);

            HomeEmpty.Padding = new Avalonia.Thickness(responsive ? 24 : 48);

            HomeEmptyContent.ContentSized = true;
            HomeEmptyContent.Centered = !responsive;
            HomeEmptyContent.TitleFontSize = responsive ? 20 : 22;
            HomeEmptyContent.Gap = responsive ? 16 : 20;
            HomeEmptyContent.ActionHeight = responsive ? 48 : 40;

            UpdateRecentLayout();
        }

        void UpdateRecentLayout()
        {
            if (RecentItems.ItemsPanelRoot is not WrapPanel panel || Bounds.Width <= 0)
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
            if (items.ItemsPanelRoot is not WrapPanel panel || Bounds.Width <= 0)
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
                foreach (var artwork in cover.GetVisualDescendants().OfType<Musify.Native.Shared.Components.ArtworkImage>())
                    artwork.Width = artwork.Height = cover.Width;
            }
        }
    }
}
