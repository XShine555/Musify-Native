using Avalonia;
using Avalonia.Controls;
using Avalonia.Reactive;

namespace Musify.Native.Shared.Behaviors
{
    // Unlike ViewportClasses (application width), this follows the control's own layout width, which also depends on
    // the sidebar and the queue panel.
    public sealed class ContainerWidthClass
    {
        public static readonly AttachedProperty<string?> ClassNameProperty =
            AvaloniaProperty.RegisterAttached<ContainerWidthClass, Control, string?>("ClassName");

        public static readonly AttachedProperty<double> AtLeastWidthProperty =
            AvaloniaProperty.RegisterAttached<ContainerWidthClass, Control, double>("AtLeastWidth", double.NaN);

        public static readonly AttachedProperty<double> AtMostWidthProperty =
            AvaloniaProperty.RegisterAttached<ContainerWidthClass, Control, double>("AtMostWidth", double.NaN);

        static readonly AttachedProperty<IDisposable?> _subscriptionProperty =
            AvaloniaProperty.RegisterAttached<ContainerWidthClass, Control, IDisposable?>("Subscription");

        static ContainerWidthClass()
        {
            ClassNameProperty.Changed.AddClassHandler<Control>(OnSettingChanged);
            AtLeastWidthProperty.Changed.AddClassHandler<Control>(OnSettingChanged);
            AtMostWidthProperty.Changed.AddClassHandler<Control>(OnSettingChanged);
        }

        public static string? GetClassName(Control control) => control.GetValue(ClassNameProperty);

        public static void SetClassName(Control control, string? value) => control.SetValue(ClassNameProperty, value);

        public static double GetAtLeastWidth(Control control) => control.GetValue(AtLeastWidthProperty);

        public static void SetAtLeastWidth(Control control, double value) =>
            control.SetValue(AtLeastWidthProperty, value);

        public static double GetAtMostWidth(Control control) => control.GetValue(AtMostWidthProperty);

        public static void SetAtMostWidth(Control control, double value) =>
            control.SetValue(AtMostWidthProperty, value);

        static void OnSettingChanged(Control control, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            control.GetValue(_subscriptionProperty)?.Dispose();
            control.SetValue(_subscriptionProperty, null);

            var className = GetClassName(control);
            if (string.IsNullOrEmpty(className))
                return;

            var subscription = control.GetObservable(Visual.BoundsProperty).Subscribe(
                new AnonymousObserver<Rect>(bounds => Apply(control, className, bounds.Width)));
            control.SetValue(_subscriptionProperty, subscription);
        }

        static void Apply(Control control, string className, double width)
        {
            var atLeastWidth = GetAtLeastWidth(control);
            var atMostWidth = GetAtMostWidth(control);
            var isAtLeast = double.IsNaN(atLeastWidth) || width >= atLeastWidth;
            var isAtMost = double.IsNaN(atMostWidth) || width <= atMostWidth;

            control.Classes.Set(className, width > 0 && isAtLeast && isAtMost);
        }
    }
}
