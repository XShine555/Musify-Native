using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;

namespace Musify.Native.Shared.Behaviors
{
    public sealed class CompositionPageTransition : IPageTransition
    {
        readonly PageMotionAxis _axis;

        readonly double _enteringOffsetRatio;

        readonly double _leavingOffsetRatio;

        readonly bool _isFading;

        readonly TimeSpan _duration;

        public CompositionPageTransition(
            PageMotionAxis axis,
            double enteringOffsetRatio,
            double leavingOffsetRatio,
            bool isFading,
            TimeSpan duration)
        {
            _axis = axis;
            _enteringOffsetRatio = enteringOffsetRatio;
            _leavingOffsetRatio = leavingOffsetRatio;
            _isFading = isFading;
            _duration = duration;
        }

        public static CompositionPageTransition SharedAxis() => new CompositionPageTransition(
            PageMotionAxis.Horizontal,
            enteringOffsetRatio: 0.3,
            leavingOffsetRatio: 0.1,
            isFading: true,
            MotionSettings.Page);

        public static CompositionPageTransition CrossFade() => new CompositionPageTransition(
            PageMotionAxis.Horizontal,
            enteringOffsetRatio: 0,
            leavingOffsetRatio: 0,
            isFading: true,
            MotionSettings.Tab);

        public static CompositionPageTransition Sheet() => new CompositionPageTransition(
            PageMotionAxis.Vertical,
            enteringOffsetRatio: 1,
            leavingOffsetRatio: 0,
            isFading: false,
            MotionSettings.Sheet);

        public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            var host = (to ?? from)?.GetVisualParent<Visual>();
            if (host == null || !MotionSettings.ArePageTransitionsEnabled)
            {
                Finish(from, to);
                return;
            }

            var size = _axis == PageMotionAxis.Horizontal ? host.Bounds.Width : host.Bounds.Height;
            var enteringShift = size * _enteringOffsetRatio;
            var leavingShift = size * _leavingOffsetRatio;

            if (to != null)
            {
                to.IsVisible = true;
                to.ZIndex = forward ? 1 : 0;
                Animate(
                    to,
                    startShift: forward ? enteringShift : -leavingShift,
                    endShift: 0,
                    startOpacity: 0,
                    endOpacity: 1,
                    MotionSettings.EmphasizedDecelerate,
                    fadeFraction: 0.6);
            }

            if (from != null)
            {
                from.ZIndex = forward ? 0 : 1;
                Animate(
                    from,
                    startShift: 0,
                    endShift: forward ? -leavingShift : enteringShift,
                    startOpacity: 1,
                    endOpacity: 0,
                    MotionSettings.EmphasizedAccelerate,
                    fadeFraction: 0.4);
            }

            try
            {
                await Task.Delay(_duration, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            Finish(from, to);
        }

        void Animate(
            Visual visual,
            double startShift,
            double endShift,
            double startOpacity,
            double endOpacity,
            Easing easing,
            double fadeFraction)
        {
            var compositionVisual = ElementComposition.GetElementVisual(visual);
            if (compositionVisual == null)
                return;

            var compositor = compositionVisual.Compositor;
            var restingOffset = compositionVisual.Offset;

            var offsetAnimation = compositor.CreateVector3DKeyFrameAnimation();
            offsetAnimation.Target = "Offset";
            offsetAnimation.Duration = _duration;
            offsetAnimation.InsertKeyFrame(0f, ShiftedOffset(restingOffset, startShift), easing);
            offsetAnimation.InsertKeyFrame(1f, ShiftedOffset(restingOffset, endShift), easing);
            compositionVisual.StartAnimation("Offset", offsetAnimation);

            if (!_isFading)
                return;

            var opacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            opacityAnimation.Target = "Opacity";
            // The fade finishes before the slide settles, so the motion reads as one quick gesture.
            opacityAnimation.Duration = _duration * fadeFraction;
            opacityAnimation.InsertKeyFrame(0f, (float)startOpacity, MotionSettings.Standard);
            opacityAnimation.InsertKeyFrame(1f, (float)endOpacity, MotionSettings.Standard);
            compositionVisual.StartAnimation("Opacity", opacityAnimation);
        }

        Vector3D ShiftedOffset(Vector3D restingOffset, double shift) => _axis == PageMotionAxis.Horizontal
            ? new Vector3D(restingOffset.X + shift, restingOffset.Y, restingOffset.Z)
            : new Vector3D(restingOffset.X, restingOffset.Y + shift, restingOffset.Z);

        static void Finish(Visual? from, Visual? to)
        {
            if (to != null)
            {
                Restore(to);
                to.ClearValue(Visual.ZIndexProperty);
                to.IsVisible = true;
            }

            if (from != null)
            {
                from.IsVisible = false;
                Restore(from);
                from.ClearValue(Visual.ZIndexProperty);
            }
        }

        static void Restore(Visual visual)
        {
            var compositionVisual = ElementComposition.GetElementVisual(visual);
            if (compositionVisual == null)
                return;

            compositionVisual.StopAnimation("Offset");
            compositionVisual.StopAnimation("Opacity");
            var opacity = (float)visual.Opacity;
            var offset = new Vector3D(visual.Bounds.X, visual.Bounds.Y, 0);

            compositionVisual.Opacity = opacity == 0 ? 1 : 0;
            compositionVisual.Opacity = opacity;
            compositionVisual.Offset = new Vector3D(offset.X + 1, offset.Y, offset.Z);
            compositionVisual.Offset = offset;
        }
    }
}
