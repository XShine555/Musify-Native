using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Musify.Native.Shell
{
    // Mirrors the web page transition: the old page fades out over 140ms while it drifts up 4px,
    // and the new page fades in over 200ms while it settles from 4px below.
    public sealed class PageTransition
    {
        const double OffsetPixels = 4;

        static readonly TimeSpan ExitDuration = TimeSpan.FromMilliseconds(140);

        static readonly TimeSpan EnterDuration = TimeSpan.FromMilliseconds(200);

        readonly ContentControl _host;

        readonly Image _snapshot;

        readonly DispatcherTimer _cleanupTimer;

        readonly Transitions _enterTransitions;

        readonly Transitions _exitTransitions;

        public PageTransition(ContentControl host, Image snapshot)
        {
            _host = host;
            _snapshot = snapshot;

            var exitEasing = new SplineEasing(0.55, 0.055, 0.675, 0.19);
            var enterEasing = new SplineEasing(0.2, 0.8, 0.2, 1);

            _exitTransitions = new Transitions
            {
                new DoubleTransition { Property = Visual.OpacityProperty, Duration = ExitDuration, Easing = exitEasing },
                new TransformOperationsTransition
                {
                    Property = Visual.RenderTransformProperty,
                    Duration = ExitDuration,
                    Easing = exitEasing
                }
            };
            _enterTransitions = new Transitions
            {
                new DoubleTransition { Property = Visual.OpacityProperty, Duration = EnterDuration, Easing = enterEasing },
                new TransformOperationsTransition
                {
                    Property = Visual.RenderTransformProperty,
                    Duration = EnterDuration,
                    Easing = enterEasing
                }
            };

            _cleanupTimer = new DispatcherTimer { Interval = EnterDuration + TimeSpan.FromMilliseconds(40) };
            _cleanupTimer.Tick += (_, _) => Finish();
        }

        public void Run(Action swapContent)
        {
            var size = _host.Bounds.Size;
            var canAnimate = _host.Content != null
                && _host.IsEffectivelyVisible
                && size.Width >= 1
                && size.Height >= 1;

            if (!canAnimate)
            {
                swapContent();
                return;
            }

            Finish();

            var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height)));
            bitmap.Render(_host);

            _snapshot.Transitions = null;
            _snapshot.Source = bitmap;
            _snapshot.Opacity = 1;
            _snapshot.RenderTransform = TransformOperations.Parse("translateY(0px)");
            _snapshot.IsVisible = true;

            swapContent();

            _host.Transitions = null;
            _host.Opacity = 0;
            _host.RenderTransform = TransformOperations.Parse($"translateY({OffsetPixels}px)");

            // Re-enable the transitions only after the start state is applied, so they animate toward the end state.
            Dispatcher.UIThread.Post(
                () =>
                {
                    _snapshot.Transitions = _exitTransitions;
                    _host.Transitions = _enterTransitions;
                    _snapshot.Opacity = 0;
                    _snapshot.RenderTransform = TransformOperations.Parse($"translateY({-OffsetPixels}px)");
                    _host.Opacity = 1;
                    _host.RenderTransform = TransformOperations.Parse("translateY(0px)");
                },
                DispatcherPriority.Render);

            _cleanupTimer.Start();
        }

        void Finish()
        {
            _cleanupTimer.Stop();
            _snapshot.IsVisible = false;
            _snapshot.Source = null;
            _snapshot.Transitions = null;
            _host.Transitions = null;
            _host.Opacity = 1;
            _host.RenderTransform = null;
        }
    }
}
