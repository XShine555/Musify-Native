using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Musify.Native.Shared.Behaviors
{
    /// <summary>Eases mouse wheel and touchpad scrolling of every vertical ScrollViewer instead of jumping.</summary>
    public static class SmoothWheelScroll
    {
        const double PixelsPerWheelNotch = 100;

        const double SmoothingTimeSeconds = 0.07;

        const double SettleDistancePixels = 0.5;

        static readonly ConditionalWeakTable<ScrollViewer, ScrollState> States = new();

        sealed class ScrollState
        {
            public double TargetOffsetY;

            public bool IsAnimating;

            public TimeSpan LastFrame;
        }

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

            // The tunnel reaches the outer viewer first, so only the viewer closest to the pointer acts.
            if (e.Source is not Visual source || !ReferenceEquals(source.FindAncestorOfType<ScrollViewer>(includeSelf: true), viewer))
                return;

            var maxOffsetY = viewer.Extent.Height - viewer.Viewport.Height;
            var state = States.GetValue(viewer, _ => new ScrollState());
            var baseOffsetY = state.IsAnimating ? state.TargetOffsetY : viewer.Offset.Y;
            var targetOffsetY = Math.Clamp(baseOffsetY - e.Delta.Y * PixelsPerWheelNotch, 0, maxOffsetY);
            if (Math.Abs(targetOffsetY - viewer.Offset.Y) < SettleDistancePixels && !state.IsAnimating)
                return;

            e.Handled = true;
            state.TargetOffsetY = targetOffsetY;
            if (state.IsAnimating || TopLevel.GetTopLevel(viewer) is not { } topLevel)
                return;

            state.IsAnimating = true;
            state.LastFrame = TimeSpan.Zero;
            topLevel.RequestAnimationFrame(frame => Step(viewer, state, topLevel, frame));
        }

        static void Step(ScrollViewer viewer, ScrollState state, TopLevel topLevel, TimeSpan frame)
        {
            var elapsedSeconds = state.LastFrame == TimeSpan.Zero ? 1.0 / 60 : (frame - state.LastFrame).TotalSeconds;
            state.LastFrame = frame;

            var remaining = state.TargetOffsetY - viewer.Offset.Y;
            if (Math.Abs(remaining) < SettleDistancePixels)
            {
                viewer.Offset = new Vector(viewer.Offset.X, state.TargetOffsetY);
                state.IsAnimating = false;
                return;
            }

            var progress = 1 - Math.Exp(-Math.Max(elapsedSeconds, 0) / SmoothingTimeSeconds);
            viewer.Offset = new Vector(viewer.Offset.X, viewer.Offset.Y + remaining * progress);
            topLevel.RequestAnimationFrame(next => Step(viewer, state, topLevel, next));
        }
    }
}
