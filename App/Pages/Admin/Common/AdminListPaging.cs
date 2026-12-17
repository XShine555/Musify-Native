using Avalonia.Controls;
using Musify.Native.Core.Pages.Admin.Lists;

namespace Musify.Native.Pages.Admin.Common
{
    // Administration lists load while their page is shown and fetch the next page near the end, like the WebApp
    // infinite scroll trigger.
    static class AdminListPaging
    {
        const double LoadMoreDistance = 200;

        public static void Attach(Control page, ScrollViewer scroll)
        {
            page.AttachedToVisualTree += (_, _) =>
            {
                if (page.DataContext is IAdminListViewModel list)
                    list.Activate();
            };
            page.DetachedFromVisualTree += (_, _) =>
            {
                if (page.DataContext is IAdminListViewModel list)
                    list.Deactivate();
            };
            scroll.ScrollChanged += (_, _) =>
            {
                if (page.DataContext is IAdminListViewModel list
                    && scroll.Extent.Height - scroll.Viewport.Height - scroll.Offset.Y <= LoadMoreDistance)
                    list.RequestNextPage();
            };
        }
    }
}
