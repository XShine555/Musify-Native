using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Musify.Native.Shared.Behaviors
{
    public static class SmoothWheelScroll
    {
        const double PixelsPerWheelNotch = 100;

        const double SmoothingTimeSeconds = 0.07;

        const double SettleDistancePixels = 0.5;

        static readonly ConditionalWeakTable<ScrollViewer, ScrollState> _states =
            new ConditionalWeakTable<ScrollViewer, ScrollState>();

        public static void Register()
        {
            InputElement.PointerWheelChangedEvent.AddClassHandler<ScrollViewer>(
                OnPointerWheelChanged,
                RoutingStrategies.Tunnel);
        }

        static void OnPointerWheelChanged(ScrollViewer viewer, PointerWheelEventArgs e)
        {
            if (e.Handled || !MotionSettings.IsEnabled || e.KeyModifiers != KeyModifiers.None || e.Delta.Y == 0)
                return;

            if (viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled
                || viewer.Extent.Height <= viewer.Viewport.Height)
                return;

            if (e.Source is not Visual source || !ReferenceEquals(source.FindAncestorOfType<ScrollViewer>(includeSelf: true), viewer))
                return;

            var maxOffsetY = viewer.Extent.Height - viewer.Viewport.Height;
            var state = _states.GetValue(viewer, _ => new ScrollState());
            var isContinuing = state.IsAnimating && state.TryFollow(viewer);
            var baseOffsetY = isContinuing ? state.TargetOffsetY : viewer.Offset.Y;
            var targetOffsetY = Math.Clamp(baseOffsetY - e.Delta.Y * PixelsPerWheelNotch, 0, maxOffsetY);
            if (Math.Abs(targetOffsetY - viewer.Offset.Y) < SettleDistancePixels && !state.IsAnimating)
                return;

            e.Handled = true;
            state.TargetOffsetY = targetOffsetY;
            state.Remember(viewer);
            var topLevel = TopLevel.GetTopLevel(viewer);
            if (state.IsAnimating || topLevel == null)
                return;

            state.IsAnimating = true;
            state.LastFrame = TimeSpan.Zero;
            topLevel.RequestAnimationFrame(frame => Step(viewer, state, topLevel, frame));
        }

        static void Step(ScrollViewer viewer, ScrollState state, TopLevel topLevel, TimeSpan frame)
        {
            var elapsedSeconds = state.LastFrame == TimeSpan.Zero ? 1.0 / 60 : (frame - state.LastFrame).TotalSeconds;
            state.LastFrame = frame;
            if (!state.TryFollow(viewer))
            {
                state.IsAnimating = false;
                return;
            }

            state.TargetOffsetY = Math.Clamp(
                state.TargetOffsetY,
                0,
                Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height));
            var remaining = state.TargetOffsetY - viewer.Offset.Y;
            if (Math.Abs(remaining) < SettleDistancePixels)
            {
                viewer.Offset = new Vector(viewer.Offset.X, state.TargetOffsetY);
                state.IsAnimating = false;
                return;
            }

            var progress = 1 - Math.Exp(-Math.Max(elapsedSeconds, 0) / SmoothingTimeSeconds);
            viewer.Offset = new Vector(viewer.Offset.X, viewer.Offset.Y + remaining * progress);
            state.Remember(viewer);
            topLevel.RequestAnimationFrame(next => Step(viewer, state, topLevel, next));
        }

        sealed class ScrollState
        {
            public double TargetOffsetY;

            public bool IsAnimating;

            public TimeSpan LastFrame;

            double _appliedOffsetY;

            double _extentHeight;

            public void Remember(ScrollViewer viewer)
            {
                _appliedOffsetY = viewer.Offset.Y;
                _extentHeight = viewer.Extent.Height;
            }

            public bool TryFollow(ScrollViewer viewer)
            {
                var externalShift = viewer.Offset.Y - _appliedOffsetY;
                if (externalShift == 0)
                    return true;

                if (viewer.Extent.Height == _extentHeight)
                    return false;

                TargetOffsetY += externalShift;
                Remember(viewer);

                return true;
            }
        }
    }
}
