using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Platform;
using Musify.Native.Core.Services.Ui;
using AvaloniaSize = Avalonia.Size;

namespace Musify.Native.Shared.Components.Icons
{
    public sealed class MusifyIcon : TemplatedControl
    {
        sealed record IconData(double Width, double Height, Geometry[] Paths);

        const double BrandWidth = 36;

        const double BrandHeight = 27;

        static readonly Vector _naturalScale = new Vector(1, 1);

        static readonly Lazy<IReadOnlyDictionary<IconKind, IconData>> _icons =
            new Lazy<IReadOnlyDictionary<IconKind, IconData>>(LoadIcons);

        IconTone _tone;

        public IconTone Tone => _tone;

        public static readonly StyledProperty<IconKind> KindProperty =
            AvaloniaProperty.Register<MusifyIcon, IconKind>(nameof(Kind), IconKind.Music);

        public static readonly StyledProperty<double> SizeProperty =
            AvaloniaProperty.Register<MusifyIcon, double>(nameof(Size), 24);

        public static readonly StyledProperty<Vector> ArtworkScaleProperty =
            AvaloniaProperty.Register<MusifyIcon, Vector>(nameof(ArtworkScale), _naturalScale);

        static readonly Geometry _brandPlay =
            Geometry.Parse("M24.25 8.02C24.25 6.37 26.13 5.45 27.42 6.46L34.37 11.91C35.4 12.72 35.4 14.28 34.37 15.09L27.42 20.54C26.13 21.55 24.25 20.63 24.25 18.98V8.02Z");

        static MusifyIcon()
        {
            AffectsRender<MusifyIcon>(KindProperty, SizeProperty, ForegroundProperty, ArtworkScaleProperty);
            AffectsMeasure<MusifyIcon>(SizeProperty);
        }

        public IconKind Kind
        {
            get => GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        public double Size
        {
            get => GetValue(SizeProperty);
            set => SetValue(SizeProperty, value);
        }

        public Vector ArtworkScale
        {
            get => GetValue(ArtworkScaleProperty);
            set => SetValue(ArtworkScaleProperty, value);
        }

        public void SetTone(IconTone tone)
        {
            if (tone == IconTone.Unknown)
                throw new ArgumentOutOfRangeException(nameof(tone), tone, "An icon needs a known tone.");

            if (_tone == tone)
                return;

            _tone = tone;
            var resource = tone == IconTone.Accent ? "Musify.Brush.Icon.Accent" : "Musify.Brush.Icon.Secondary";
            this.Bind(ForegroundProperty, this.GetResourceObservable(resource));
        }

        protected override AvaloniaSize MeasureOverride(AvaloniaSize availableSize) => new AvaloniaSize(Size, Size);

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var width = Math.Min(Bounds.Width, Kind == IconKind.Brand ? 40 : Size);
            var height = Math.Min(Bounds.Height, Kind == IconKind.Brand ? 30 : Size);
            Draw(
                context,
                Kind,
                new Rect((Bounds.Width - width) / 2, (Bounds.Height - height) / 2, width, height),
                Foreground,
                ArtworkScale);
        }

        internal static void Draw(DrawingContext context, IconKind kind, Rect bounds, IBrush? foreground) =>
            Draw(context, kind, bounds, foreground, _naturalScale);

        static void Draw(
            DrawingContext context,
            IconKind kind,
            Rect bounds,
            IBrush? foreground,
            Vector artworkScale)
        {
            if (kind == IconKind.Brand)
            {
                DrawBrand(context, bounds, foreground);
                return;
            }

            if (!_icons.Value.TryGetValue(kind, out var icon))
                return;

            using (context.PushTransform(CreateFitTransform(bounds, icon.Width, icon.Height)))
            {
                foreach (var geometry in icon.Paths)
                {
                    if (artworkScale == _naturalScale)
                    {
                        context.DrawGeometry(foreground, null, geometry);
                        continue;
                    }

                    using (context.PushTransform(CreateScaleAround(geometry.Bounds.Center, artworkScale)))
                        context.DrawGeometry(foreground, null, geometry);
                }
            }
        }

        static void DrawBrand(DrawingContext context, Rect bounds, IBrush? foreground)
        {
            using (context.PushTransform(CreateFitTransform(bounds, BrandWidth, BrandHeight)))
            {
                context.DrawRectangle(foreground, null, new Rect(1.25, 11, 3.5, 5), 1.75, 1.75);
                context.DrawRectangle(foreground, null, new Rect(7, 9, 3.5, 9), 1.75, 1.75);
                context.DrawRectangle(foreground, null, new Rect(12.75, 6, 3.5, 15), 1.75, 1.75);
                context.DrawRectangle(foreground, null, new Rect(18.5, 3, 3.5, 21), 1.75, 1.75);
                context.DrawGeometry(foreground, null, _brandPlay);
            }
        }

        static Matrix CreateScaleAround(Point center, Vector scale) =>
            Matrix.CreateTranslation(-center.X, -center.Y)
            * Matrix.CreateScale(scale.X, scale.Y)
            * Matrix.CreateTranslation(center.X, center.Y);

        static Matrix CreateFitTransform(Rect bounds, double width, double height)
        {
            var scale = Math.Min(bounds.Width / width, bounds.Height / height);

            return Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(
                bounds.X + (bounds.Width - width * scale) / 2,
                bounds.Y + (bounds.Height - height * scale) / 2);
        }

        static IReadOnlyDictionary<IconKind, IconData> LoadIcons()
        {
            using var stream = AssetLoader.Open(new Uri("avares://Musify.Native/Assets/Icons/Icons.json"));
            using var document = JsonDocument.Parse(stream);

            return document.RootElement.EnumerateObject().ToDictionary(item => Enum.Parse<IconKind>(item.Name), item => new IconData(
                item.Value.GetProperty("width").GetDouble(), item.Value.GetProperty("height").GetDouble(),
                item.Value.GetProperty("paths").EnumerateArray()
                    .Select(path => ParsePath(path.GetString() ?? throw new InvalidDataException("Icon path is missing.")))
                    .ToArray()));
        }

        static Geometry ParsePath(string path) =>
            Geometry.Parse(
                path.StartsWith("F0 ", StringComparison.Ordinal) || path.StartsWith("F1 ", StringComparison.Ordinal)
                    ? path
                    : "F1 " + path);
    }
}
