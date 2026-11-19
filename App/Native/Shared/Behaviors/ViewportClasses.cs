using Avalonia;
using Avalonia.Controls;
using Avalonia.Reactive;
using Avalonia.VisualTree;

namespace Native.Shared.Behaviors
{
    /// <summary>
    /// Mirrors the application width into breakpoint style classes so that width-dependent layout is declared in
    /// XAML selectors. The width comes from the nearest ancestor marked with <see cref="IsSourceProperty"/> (the
    /// main shell); when there is none, the element's own width is used.
    /// </summary>
    public sealed class ViewportClasses
    {
        public const string WideClass = "viewport-wide";

        public const string CompactClass = "viewport-compact";

        public const string PhoneClass = "viewport-phone";

        public const string NarrowClass = "viewport-narrow";

        const double CompactMaxWidth = 1024;

        const double PhoneMaxWidth = 767;

        const double NarrowMaxWidth = 600;

        public static readonly AttachedProperty<bool> IsSourceProperty =
            AvaloniaProperty.RegisterAttached<ViewportClasses, AvaloniaObject, bool>("IsSource");

        public static readonly AttachedProperty<bool> IsTrackedProperty =
            AvaloniaProperty.RegisterAttached<ViewportClasses, Control, bool>("IsTracked");

        /// <summary>
        /// Forces the wide classes for a subtree (for example the desktop queue, which is only shown on wide shells),
        /// whatever the width of its source. Descendants of a control with this flag always get <see cref="WideClass"/>.
        /// </summary>
        public static readonly AttachedProperty<bool> ForceWideProperty =
            AvaloniaProperty.RegisterAttached<ViewportClasses, AvaloniaObject, bool>("ForceWide");

        static readonly AttachedProperty<IDisposable?> _subscriptionProperty =
            AvaloniaProperty.RegisterAttached<ViewportClasses, Control, IDisposable?>("Subscription");

        static ViewportClasses()
        {
            IsTrackedProperty.Changed.AddClassHandler<Control>(OnIsTrackedChanged);
        }

        public static bool GetIsSource(AvaloniaObject element) => element.GetValue(IsSourceProperty);

        public static void SetIsSource(AvaloniaObject element, bool value) => element.SetValue(IsSourceProperty, value);

        public static bool GetForceWide(AvaloniaObject element) => element.GetValue(ForceWideProperty);

        public static void SetForceWide(AvaloniaObject element, bool value) => element.SetValue(ForceWideProperty, value);

        public static bool GetIsTracked(AvaloniaObject element) => element.GetValue(IsTrackedProperty);

        public static void SetIsTracked(AvaloniaObject element, bool value) => element.SetValue(IsTrackedProperty, value);

        static void OnIsTrackedChanged(Control control, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            if ((eventArgs.NewValue as bool?) == true)
            {
                control.AttachedToVisualTree += OnAttachedToVisualTree;
                control.DetachedFromVisualTree += OnDetachedFromVisualTree;

                if (control.IsAttachedToVisualTree())
                    Subscribe(control);
            }
            else
            {
                control.AttachedToVisualTree -= OnAttachedToVisualTree;
                control.DetachedFromVisualTree -= OnDetachedFromVisualTree;
                Unsubscribe(control);
            }
        }

        static void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs eventArgs)
        {
            var control = sender as Control;
            if (control != null)
                Subscribe(control);
        }

        static void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs eventArgs)
        {
            var control = sender as Control;
            if (control != null)
                Unsubscribe(control);
        }

        static void Subscribe(Control control)
        {
            Unsubscribe(control);

            Visual source = control.GetSelfAndVisualAncestors()
                .FirstOrDefault(visual => GetIsSource(visual))
                ?? control;
            var forceWide = control.GetSelfAndVisualAncestors().Any(visual => GetForceWide(visual));

            var subscription = source.GetObservable(Visual.BoundsProperty).Subscribe(
                new AnonymousObserver<Rect>(bounds =>
                    Apply(control, forceWide ? double.PositiveInfinity : bounds.Width)));
            control.SetValue(_subscriptionProperty, subscription);
        }

        static void Unsubscribe(Control control)
        {
            control.GetValue(_subscriptionProperty)?.Dispose();
            control.SetValue(_subscriptionProperty, null);
        }

        static void Apply(Control control, double width)
        {
            control.Classes.Set(WideClass, width > CompactMaxWidth);
            control.Classes.Set(CompactClass, width <= CompactMaxWidth);
            control.Classes.Set(PhoneClass, width <= PhoneMaxWidth);
            control.Classes.Set(NarrowClass, width <= NarrowMaxWidth);
        }
    }
}
