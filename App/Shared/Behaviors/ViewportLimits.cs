using Avalonia;

namespace Musify.Native.Shared.Behaviors
{
    public sealed record ViewportLimits(double MinWidth, double MinHeight, double MaxWidth)
    {
        public static ViewportLimits Unlimited { get; } = new ViewportLimits(0, 0, double.PositiveInfinity);

        public static ViewportLimits Desktop { get; } =
            new ViewportLimits(ViewportClasses.CompactMaxWidth + 1, 600, double.PositiveInfinity);

        public static ViewportLimits Mobile { get; } = new ViewportLimits(0, 0, ViewportClasses.CompactMaxWidth);

        public Size Fit(Size size) =>
            new Size(Math.Clamp(size.Width, MinWidth, MaxWidth), Math.Max(size.Height, MinHeight));
    }
}
