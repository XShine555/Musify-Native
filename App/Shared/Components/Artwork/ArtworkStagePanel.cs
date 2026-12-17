using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Artwork
{
    // Lays out a square artwork above its metadata, both centered horizontally. The artwork side follows the offered
    // width (less WidthInset) and, when FitsHeight is set, the offered height (less HeightInset), kept between
    // MinSide and MaxSide. With CenterChrome set, the stage is also centered vertically: the free height left after
    // the artwork and CenterChrome moves it down by half.
    public sealed class ArtworkStagePanel : Panel
    {
        public static readonly StyledProperty<double> MinSideProperty =
            AvaloniaProperty.Register<ArtworkStagePanel, double>(nameof(MinSide));

        public static readonly StyledProperty<double> MaxSideProperty =
            AvaloniaProperty.Register<ArtworkStagePanel, double>(nameof(MaxSide), double.PositiveInfinity);

        public static readonly StyledProperty<double> WidthInsetProperty =
            AvaloniaProperty.Register<ArtworkStagePanel, double>(nameof(WidthInset));

        public static readonly StyledProperty<double> HeightInsetProperty =
            AvaloniaProperty.Register<ArtworkStagePanel, double>(nameof(HeightInset));

        public static readonly StyledProperty<bool> FitsHeightProperty =
            AvaloniaProperty.Register<ArtworkStagePanel, bool>(nameof(FitsHeight));

        public static readonly StyledProperty<double> CenterChromeProperty =
            AvaloniaProperty.Register<ArtworkStagePanel, double>(nameof(CenterChrome), double.NaN);

        public static readonly StyledProperty<double> SpacingProperty =
            AvaloniaProperty.Register<ArtworkStagePanel, double>(nameof(Spacing));

        static ArtworkStagePanel()
        {
            AffectsMeasure<ArtworkStagePanel>(
                MinSideProperty,
                MaxSideProperty,
                WidthInsetProperty,
                HeightInsetProperty,
                FitsHeightProperty,
                CenterChromeProperty,
                SpacingProperty);
        }

        public double MinSide
        {
            get => GetValue(MinSideProperty);
            set => SetValue(MinSideProperty, value);
        }

        public double MaxSide
        {
            get => GetValue(MaxSideProperty);
            set => SetValue(MaxSideProperty, value);
        }

        public double WidthInset
        {
            get => GetValue(WidthInsetProperty);
            set => SetValue(WidthInsetProperty, value);
        }

        public double HeightInset
        {
            get => GetValue(HeightInsetProperty);
            set => SetValue(HeightInsetProperty, value);
        }

        public bool FitsHeight
        {
            get => GetValue(FitsHeightProperty);
            set => SetValue(FitsHeightProperty, value);
        }

        public double CenterChrome
        {
            get => GetValue(CenterChromeProperty);
            set => SetValue(CenterChromeProperty, value);
        }

        public double Spacing
        {
            get => GetValue(SpacingProperty);
            set => SetValue(SpacingProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Children.Count < 2)
                return default;

            var artwork = Children[0];
            var metadata = Children[1];
            var side = ResolveSide(availableSize);
            artwork.Measure(new Size(side, side));
            metadata.Measure(new Size(availableSize.Width, double.PositiveInfinity));

            var top = ResolveTop(availableSize.Height, side);
            var width = Math.Max(side, metadata.DesiredSize.Width);
            var height = top + side + Spacing + metadata.DesiredSize.Height;

            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Children.Count < 2)
                return finalSize;

            var artwork = Children[0];
            var metadata = Children[1];
            var side = ResolveSide(finalSize);
            var top = ResolveTop(finalSize.Height, side);

            artwork.Arrange(new Rect((finalSize.Width - side) / 2, top, side, side));
            metadata.Arrange(new Rect(
                (finalSize.Width - metadata.DesiredSize.Width) / 2,
                top + side + Spacing,
                metadata.DesiredSize.Width,
                metadata.DesiredSize.Height));

            return finalSize;
        }

        double ResolveSide(Size size)
        {
            var side = size.Width - WidthInset;

            if (FitsHeight && !double.IsInfinity(size.Height))
                side = Math.Min(side, size.Height - HeightInset);

            return Math.Max(MinSide, Math.Min(MaxSide, side));
        }

        double ResolveTop(double height, double side) =>
            double.IsNaN(CenterChrome) || double.IsInfinity(height)
                ? 0
                : Math.Max(0, (height - side - CenterChrome) / 2);
    }
}
