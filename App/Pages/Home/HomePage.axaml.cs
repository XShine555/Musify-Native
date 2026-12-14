using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Home
{
    public partial class HomePage : View<HomeViewModel>
    {
        const double CompactMaxWidth = 1024;

        public HomePage()
        {
            InitializeComponent();
            SizeChanged += (_, eventArgs) => UpdateEmptyStateForWidth(eventArgs.NewSize.Width);
            AttachedToVisualTree += (_, _) => UpdateEmptyStateForWidth(Bounds.Width);
        }

        // EmptyState exposes its sizes as properties, not classes, so the compact values are set here.
        void UpdateEmptyStateForWidth(double width)
        {
            var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
            var isCompact = applicationWidth <= CompactMaxWidth;

            HomeEmpty.Classes.Set("responsive", isCompact);
            HomeEmpty.Padding = new Thickness(isCompact ? 24 : 48);

            HomeEmptyContent.ContentSized = true;
            HomeEmptyContent.Centered = !isCompact;
            HomeEmptyContent.TitleFontSize = isCompact ? 20 : 22;
            HomeEmptyContent.Gap = isCompact ? 16 : 20;
            HomeEmptyContent.ActionHeight = isCompact ? 48 : 40;
        }
    }
}
