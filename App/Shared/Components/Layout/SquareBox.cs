using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Layout
{
    // Mirrors CSS width: 100% with aspect-ratio: 1. The child is as tall as the available width.
    public sealed class SquareBox : Decorator
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            if (double.IsInfinity(availableSize.Width))
                return base.MeasureOverride(availableSize);

            var side = availableSize.Width;
            Child?.Measure(new Size(side, side));
            return new Size(side, side);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var side = finalSize.Width;
            Child?.Arrange(new Rect(0, 0, side, side));
            return new Size(side, side);
        }
    }
}
