using Avalonia;
using Avalonia.Controls;
using Avalonia.Reactive;
using Avalonia.VisualTree;

namespace Musify.Native.Shared.Behaviors
{
    public sealed class ViewportClasses
    {
        public const string WideClass = "viewport-wide";

        public const string CompactClass = "viewport-compact";

        public const string PhoneClass = "viewport-phone";

        public const string NarrowClass = "viewport-narrow";

        public const string LaptopClass = "viewport-laptop";

        public const string ShortClass = "viewport-short";

        public const double PhoneMaxWidth = 767;

        const double CompactMaxWidth = 1024;

        const double NarrowMaxWidth = 600;

        const double LaptopMaxWidth = 1280;

        const double ShortMaxHeight = 568;

        public static readonly AttachedProperty<bool> IsSourceProperty =
            AvaloniaProperty.RegisterAttached<ViewportClasses, AvaloniaObject, bool>("IsSource");

        public static readonly AttachedProperty<bool> IsTrackedProperty =
            AvaloniaProperty.RegisterAttached<ViewportClasses, Control, bool>("IsTracked");

        public static readonly AttachedProperty<bool> ForceWideProperty =
            AvaloniaProperty.RegisterAttached<ViewportClasses, AvaloniaObject, bool>("ForceWide");

        static readonly AttachedProperty<IDisposable?> _subscriptionProperty =
            AvaloniaProperty.RegisterAttached<ViewportClasses, Control, IDisposable?>("Subscription");

        static ViewportClasses()
        {
            IsTrackedProperty.Changed.AddClassHandler<Control>(OnIsTrackedChanged);
        }

        public static bool IsPhone(Visual visual)
        {
            var topLevel = TopLevel.GetTopLevel(visual);

            return topLevel != null && topLevel.Bounds.Width <= PhoneMaxWidth;
        }

        public static bool IsWide(Control control) => control.Classes.Contains(WideClass);

        public static bool GetIsSource(AvaloniaObject element) => element.GetValue(IsSourceProperty);

        public static void SetIsSource(AvaloniaObject element, bool value) => element.SetValue(IsSourceProperty, value);

        public static bool GetForceWide(AvaloniaObject element) => element.GetValue(ForceWideProperty);

        public static void SetForceWide(AvaloniaObject element, bool value) => element.SetValue(ForceWideProperty, value);

        public static bool GetIsTracked(AvaloniaObject element) => element.GetValue(IsTrackedProperty);

        public static void SetIsTracked(AvaloniaObject element, bool value) => element.SetValue(IsTrackedProperty, value);

        static void OnIsTrackedChanged(Control control, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.NewValue is bool isTracked && isTracked)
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
            if (sender is Control control)
                Subscribe(control);
        }

        static void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs eventArgs)
        {
            if (sender is Control control)
                Unsubscribe(control);
        }

        static void Subscribe(Control control)
        {
            Unsubscribe(control);

            Visual source = control.GetSelfAndVisualAncestors()
                .FirstOrDefault(GetIsSource) ?? control;
            var forceWide = control.GetSelfAndVisualAncestors().Any(GetForceWide);

            var subscription = source.GetObservable(Visual.BoundsProperty).Subscribe(
                new AnonymousObserver<Rect>(bounds =>
                    Apply(
                        control,
                        forceWide ? double.PositiveInfinity : bounds.Width,
                        forceWide ? double.PositiveInfinity : bounds.Height)));
            control.SetValue(_subscriptionProperty, subscription);
        }

        static void Unsubscribe(Control control)
        {
            control.GetValue(_subscriptionProperty)?.Dispose();
            control.SetValue(_subscriptionProperty, null);
        }

        public const double DesktopMinWidth = CompactMaxWidth + 1;

        public const double DesktopMinHeight = 600;

#if !DEBUG
        static Size FitToPlatformLayout(Size size) => OperatingSystem.IsAndroid()
            ? size.WithWidth(Math.Min(size.Width, CompactMaxWidth))
            : new Size(Math.Max(size.Width, DesktopMinWidth), Math.Max(size.Height, DesktopMinHeight));
#endif

        static void Apply(Control control, double width, double height)
        {
#if !DEBUG
            var platformSize = FitToPlatformLayout(new Size(width, height));
            width = platformSize.Width;
            height = platformSize.Height;
#endif
            control.Classes.Set(WideClass, width > CompactMaxWidth);
            control.Classes.Set(CompactClass, width <= CompactMaxWidth);
            control.Classes.Set(LaptopClass, width <= LaptopMaxWidth);
            control.Classes.Set(PhoneClass, width <= PhoneMaxWidth);
            control.Classes.Set(NarrowClass, width <= NarrowMaxWidth);
            control.Classes.Set(ShortClass, height <= ShortMaxHeight);
        }
    }
}
