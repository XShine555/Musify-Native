using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Musify.Native.Pages.Admin.Common
{
    // A row background plays or opens its resource, as the WebApp stretches the name over the row. Taps on the row
    // actions stay with their buttons.
    static class AdminRowTap
    {
        public static TRow? FindRow<TRow>(object? sender, TappedEventArgs eventArgs)
            where TRow : class
        {
            if (eventArgs.Source is Control source && source.FindAncestorOfType<Button>(includeSelf: true) != null)
                return null;

            return sender is Control control && control.DataContext is TRow row ? row : null;
        }
    }
}
