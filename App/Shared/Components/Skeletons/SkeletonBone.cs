using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Musify.Native.Shared.Components.Skeletons
{
    // One placeholder shape of a loading view. A highlight sweeps over it, anchored to the window, so it crosses
    // all the shapes of a screen together.
    public sealed class SkeletonBone : Control
    {
        // No highlight is drawn below zero, which is also the look with animations off.
        public const double StaticProgress = -1;

        // A line of text is a pill slimmer than its line box, so nothing moves when the text arrives.
        const double LineInsetRatio = 0.18;

        const double HighlightHalfWidthInWindows = 0.3;

        // The highlight moves two window widths per cycle, starting one window width before the left edge.
        const double SweepInWindows = 2;

        const double HighlightAngleDegrees = 10;

        public static readonly AttachedProperty<double> ShimmerProgressProperty =
            AvaloniaProperty.RegisterAttached<SkeletonBone, Control, double>(
                "ShimmerProgress", StaticProgress, inherits: true);

        public static readonly StyledProperty<IBrush?> FillProperty =
            AvaloniaProperty.Register<SkeletonBone, IBrush?>(nameof(Fill));

        public static readonly StyledProperty<Color> HighlightProperty =
            AvaloniaProperty.Register<SkeletonBone, Color>(nameof(Highlight));

        public static readonly StyledProperty<double> CornerRadiusProperty =
            AvaloniaProperty.Register<SkeletonBone, double>(nameof(CornerRadius));

        public static readonly StyledProperty<bool> IsLineProperty =
            AvaloniaProperty.Register<SkeletonBone, bool>(nameof(IsLine));

        static SkeletonBone()
        {
            AffectsRender<SkeletonBone>(
                ShimmerProgressProperty,
                FillProperty,
                HighlightProperty,
                CornerRadiusProperty,
                IsLineProperty);
        }

        public IBrush? Fill
        {
            get => GetValue(FillProperty);
            set => SetValue(FillProperty, value);
        }

        public Color Highlight
        {
            get => GetValue(HighlightProperty);
            set => SetValue(HighlightProperty, value);
        }

        public double CornerRadius
        {
            get => GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public bool IsLine
        {
            get => GetValue(IsLineProperty);
            set => SetValue(IsLineProperty, value);
        }

        public static double GetShimmerProgress(Control control) => control.GetValue(ShimmerProgressProperty);

        public static void SetShimmerProgress(Control control, double value) =>
            control.SetValue(ShimmerProgressProperty, value);

        public override void Render(DrawingContext context)
        {
            var bounds = new Rect(Bounds.Size);
            if (IsLine)
                bounds = bounds.Deflate(new Thickness(0, bounds.Height * LineInsetRatio));

            var largestRadius = Math.Min(bounds.Width, bounds.Height) / 2;
            var radius = IsLine ? largestRadius : Math.Min(CornerRadius, largestRadius);
            var shape = new RoundedRect(bounds, radius);
            context.DrawRectangle(Fill, null, shape);

            var progress = GetShimmerProgress(this);
            var window = TopLevel.GetTopLevel(this);
            if (progress < 0 || window == null)
                return;

            var origin = this.TranslatePoint(default, window);
            if (origin.HasValue)
                context.DrawRectangle(CreateHighlight(progress, window.ClientSize, origin.Value), null, shape);
        }

        LinearGradientBrush CreateHighlight(double progress, Size window, Point origin)
        {
            var center = new Point(
                ((progress * SweepInWindows) - 1) * window.Width - origin.X,
                (window.Height / 2) - origin.Y);
            var angle = Math.PI * HighlightAngleDegrees / 180;
            var direction = new Vector(Math.Cos(angle), Math.Sin(angle));
            var reach = direction * (window.Width * HighlightHalfWidthInWindows);
            var edge = Color.FromArgb(0, Highlight.R, Highlight.G, Highlight.B);

            return new LinearGradientBrush
            {
                StartPoint = new RelativePoint(center - reach, RelativeUnit.Absolute),
                EndPoint = new RelativePoint(center + reach, RelativeUnit.Absolute),
                GradientStops =
                {
                    new GradientStop(edge, 0),
                    new GradientStop(Highlight, 0.5),
                    new GradientStop(edge, 1)
                }
            };
        }
    }
}
