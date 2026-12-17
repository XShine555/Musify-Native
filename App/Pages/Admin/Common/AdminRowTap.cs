using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Musify.Native.Pages.Admin.Common
{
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
