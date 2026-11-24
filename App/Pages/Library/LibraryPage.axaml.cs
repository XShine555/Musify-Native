using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Pages.Library
{
    public partial class LibraryPage : View<LibraryViewModel>
    {
        // Layout runs after every layout pass of the window, so the gallery is only walked again after its width or
        // its cards changed. The flag stays set until the cards exist.
        bool _isGalleryStale = true;

        public event Action<NativeRoute>? PageRequested;

        public LibraryPage()
        {
            InitializeComponent();
            SizeChanged += (_, eventArgs) =>
            {
                _isGalleryStale = true;
                UpdateMeasuredLayout(eventArgs.NewSize.Width);
            };

            PlaylistGallery.ContainerPrepared += (_, _) => _isGalleryStale = true;
            PlaylistGallery.LayoutUpdated += (_, _) =>
            {
                if (_isGalleryStale)
                    _isGalleryStale = !ApplyGallerySizing(Bounds.Width);
            };

            AttachedToVisualTree += (_, _) =>
            {
                _isGalleryStale = true;
                UpdateMeasuredLayout(Bounds.Width);
            };
        }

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
            if (sender is Button button && button.Tag is NativeRoute page)
                PageRequested?.Invoke(page);
        }

        bool ApplyGallerySizing(double width)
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

            return playlistCards.Length > 0 || !PlaylistGallery.IsEffectivelyVisible || PlaylistGallery.ItemCount == 0;
        }
    }
}
