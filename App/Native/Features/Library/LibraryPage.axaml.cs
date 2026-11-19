using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Native.Core.Services.Navigation;
using Native.Shared.Components;

namespace Native.Features.Library
{
    public partial class LibraryPage : UserControl
    {
        public event Action<NativeRoute>? PageRequested;

        public LibraryPage()
        {
            InitializeComponent();
            SizeChanged += (_, eventArgs) => UpdateMeasuredLayout(eventArgs.NewSize.Width);
            PlaylistGallery.LayoutUpdated += (_, _) => ApplyGallerySizing(Bounds.Width);
            AttachedToVisualTree += (_, _) => UpdateMeasuredLayout(Bounds.Width);
        }

        /// <summary>Sizes the shortcut grid from the measured content width. Visibility and margins are styled by viewport class.</summary>
        void UpdateMeasuredLayout(double width)
        {
            var applicationWidth = ApplicationWidth(width);
            var contentWidth = PageContent.Bounds.Width > 0 ? PageContent.Bounds.Width : width;
            var shortcutColumns = applicationWidth >= 768
                ? Math.Clamp((int)Math.Floor((contentWidth + 8) / 158), 2, 4)
                : 2;

            MobileShortcuts.Columns = shortcutColumns;
            MobileShortcuts.Rows = (4 + shortcutColumns - 1) / shortcutColumns;

            ApplyGallerySizing(width);
        }

        double ApplicationWidth(double fallback) =>
            this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? fallback;

        void OnShortcutClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var page = (sender as Button)?.Tag as NativeRoute?;
            if (page != null)
                PageRequested?.Invoke(page.Value);
        }

        /// <summary>Card widths, margins and cover sizes depend on the measured content width and the column count it implies.</summary>
        void ApplyGallerySizing(double width)
        {
            var applicationWidth = ApplicationWidth(width);
            var isDesktop = applicationWidth > 1024;
            var isTablet = applicationWidth > 767 && applicationWidth <= 1024;
            var isPhone = applicationWidth <= 767;
            var contentWidth = PageContent.Bounds.Width > 0 ? PageContent.Bounds.Width : width;
            var columnCount = isTablet
                ? Math.Max(1, (int)Math.Floor((contentWidth + 16) / 216))
                : isPhone ? 2 : 1;
            var cardWidth = isDesktop
                ? 205
                : isTablet
                    ? (contentWidth - ((columnCount - 1) * 16)) / columnCount
                    : isPhone ? (contentWidth - 16) / 2 : 205;

            var playlistCards = PageContent.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.Classes.Contains("library-gallery-card"))
                .ToArray();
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

                foreach (var cover in card.GetVisualDescendants()
                    .OfType<Border>()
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
}
