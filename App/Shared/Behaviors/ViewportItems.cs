using System.Collections;
using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Behaviors
{
    /// <summary>
    /// Feeds an <see cref="ItemsControl"/> only while the viewport matches its layout. Wide and compact
    /// templates of the same list would otherwise both be realized, doubling rows and image loads.
    /// The control must also be tracked by <see cref="ViewportClasses"/>.
    /// </summary>
    public sealed class ViewportItems
    {
        public static readonly AttachedProperty<IEnumerable?> SourceProperty =
            AvaloniaProperty.RegisterAttached<ViewportItems, ItemsControl, IEnumerable?>("Source");

        public static readonly AttachedProperty<bool> IsCompactProperty =
            AvaloniaProperty.RegisterAttached<ViewportItems, ItemsControl, bool>("IsCompact");

        static readonly AttachedProperty<bool> _isHookedProperty =
            AvaloniaProperty.RegisterAttached<ViewportItems, ItemsControl, bool>("IsHooked");

        static ViewportItems()
        {
            SourceProperty.Changed.AddClassHandler<ItemsControl>((control, _) => Hook(control));
            IsCompactProperty.Changed.AddClassHandler<ItemsControl>((control, _) => Hook(control));
        }

        public static IEnumerable? GetSource(ItemsControl control) => control.GetValue(SourceProperty);

        public static void SetSource(ItemsControl control, IEnumerable? value) => control.SetValue(SourceProperty, value);

        public static bool GetIsCompact(ItemsControl control) => control.GetValue(IsCompactProperty);

        public static void SetIsCompact(ItemsControl control, bool value) => control.SetValue(IsCompactProperty, value);

        static void Hook(ItemsControl control)
        {
            if (!control.GetValue(_isHookedProperty))
            {
                control.SetValue(_isHookedProperty, true);
                control.Classes.CollectionChanged += (_, _) => Apply(control);
            }

            Apply(control);
        }

        static void Apply(ItemsControl control)
        {
            var wantsCompact = GetIsCompact(control);
            var isCompact = control.Classes.Contains(ViewportClasses.CompactClass);
            var isWide = control.Classes.Contains(ViewportClasses.WideClass);
            var matches = wantsCompact ? isCompact : isWide;
            var source = matches ? GetSource(control) : null;
            if (!ReferenceEquals(control.ItemsSource, source))
                control.ItemsSource = source;
        }
    }
}
