using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Musify.Native.Shared.Behaviors
{
    // Mirrors the web menuTransition exit: 100ms ease-in fade with a 4px upward drift.
    // Popups disappear as soon as they close, so the close request is held until the exit finishes.
    public static class MenuExitMotion
    {
        const double OffsetPixels = 4;

        static readonly TimeSpan _exitDuration = TimeSpan.FromMilliseconds(100);

        public static void Attach(PopupFlyoutBase flyout)
        {
            var isExiting = false;

            flyout.Closing += (_, eventArgs) =>
            {
                if (isExiting || !MotionSettings.IsEnabled)
                    return;

                var presenter = FindPresenter(flyout);
                if (presenter == null)
                    return;

                eventArgs.Cancel = true;
                isExiting = true;
                Run(
                    presenter,
                    () =>
                    {
                        flyout.Hide();
                        isExiting = false;
                    });
            };
        }

        public static void Attach(ContextMenu menu)
        {
            var isExiting = false;

            menu.Closing += (_, eventArgs) =>
            {
                if (isExiting || !MotionSettings.IsEnabled)
                    return;

                if (menu.GetLogicalParent() is not Popup popup)
                    return;

                eventArgs.Cancel = true;
                isExiting = true;
                Run(
                    menu,
                    () =>
                    {
                        // A canceled close can leave Popup.IsOpen false while its host is still open.
                        popup.Close();
                        isExiting = false;
                    });
            };
        }

        static Control? FindPresenter(PopupFlyoutBase flyout)
        {
            if (flyout is Flyout simpleFlyout && simpleFlyout.Content is Control content)
                return content.FindAncestorOfType<FlyoutPresenter>();

            if (flyout is MenuFlyout menuFlyout)
            {
                return menuFlyout.Items
                    .OfType<Control>()
                    .FirstOrDefault()
                    ?.FindAncestorOfType<MenuFlyoutPresenter>();
            }

            return null;
        }

        static void Run(Control target, Action close)
        {
            var easing = MotionSettings.EaseIn;

            target.IsHitTestVisible = false;
            target.Transitions = null;
            target.RenderTransform = TransformOperations.Parse("translateY(0px) scale(1)");
            target.Transitions = new Transitions
            {
                new DoubleTransition { Property = Visual.OpacityProperty, Duration = _exitDuration, Easing = easing },
                new TransformOperationsTransition
                {
                    Property = Visual.RenderTransformProperty,
                    Duration = _exitDuration,
                    Easing = easing
                }
            };
            target.Opacity = 0;
            target.RenderTransform = TransformOperations.Parse($"translateY({-OffsetPixels}px) scale(0.97)");

            var timer = new DispatcherTimer { Interval = _exitDuration + TimeSpan.FromMilliseconds(20) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                close();

                // Presenters are reused, so the next opening must start from the style's own values.
                target.Transitions = null;
                target.ClearValue(Visual.OpacityProperty);
                target.ClearValue(Visual.RenderTransformProperty);
                target.IsHitTestVisible = true;
            };
            timer.Start();
        }
    }
}
