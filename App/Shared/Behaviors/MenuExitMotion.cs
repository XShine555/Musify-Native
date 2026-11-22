using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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

        static readonly TimeSpan ExitDuration = TimeSpan.FromMilliseconds(100);

        public static void Attach(PopupFlyoutBase flyout)
        {
            var isExiting = false;

            flyout.Closing += (_, eventArgs) =>
            {
                if (isExiting)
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
                if (isExiting)
                    return;

                eventArgs.Cancel = true;
                isExiting = true;
                Run(
                    menu,
                    () =>
                    {
                        menu.Close();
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
            var easing = new SplineEasing(0.55, 0.055, 0.675, 0.19);

            target.IsHitTestVisible = false;
            target.Transitions = null;
            target.RenderTransform = TransformOperations.Parse("translateY(0px)");
            target.Transitions = new Transitions
            {
                new DoubleTransition { Property = Visual.OpacityProperty, Duration = ExitDuration, Easing = easing },
                new TransformOperationsTransition
                {
                    Property = Visual.RenderTransformProperty,
                    Duration = ExitDuration,
                    Easing = easing
                }
            };
            target.Opacity = 0;
            target.RenderTransform = TransformOperations.Parse($"translateY({-OffsetPixels}px)");

            var timer = new DispatcherTimer { Interval = ExitDuration + TimeSpan.FromMilliseconds(20) };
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
