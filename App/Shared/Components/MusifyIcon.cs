using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Platform;

namespace Musify.Native.Shared.Components
{
    public sealed class MusifyIcon : TemplatedControl
    {
        sealed record IconData(double Width, double Height, Geometry[] Paths);

        const double BrandWidth = 36;

        const double BrandHeight = 27;

        static readonly Lazy<IReadOnlyDictionary<string, IconData>> _icons =
            new Lazy<IReadOnlyDictionary<string, IconData>>(LoadIcons);

        IconTone _tone;

        public IconTone Tone => _tone;

        public static readonly StyledProperty<string> KindProperty =
            AvaloniaProperty.Register<MusifyIcon, string>(nameof(Kind), "Music");

        public static readonly StyledProperty<double> SizeProperty =
            AvaloniaProperty.Register<MusifyIcon, double>(nameof(Size), 24);

        public static readonly StyledProperty<Vector> ArtworkScaleProperty =
            AvaloniaProperty.Register<MusifyIcon, Vector>(nameof(ArtworkScale), new Vector(1, 1));

        static IBrush CreateBrandBrush(double x, double width) => new LinearGradientBrush
        {
            StartPoint = new RelativePoint((1 - x) / width, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint((35 - x) / width, 0.5, RelativeUnit.Relative),
            GradientStops = [new GradientStop(Color.Parse("#3CA887"), 0), new GradientStop(Color.Parse("#42AA8B"), 1)]
        };

        static readonly Geometry _brandPlay =
            Geometry.Parse("M24.25 8.02C24.25 6.37 26.13 5.45 27.42 6.46L34.37 11.91C35.4 12.72 35.4 14.28 34.37 15.09L27.42 20.54C26.13 21.55 24.25 20.63 24.25 18.98V8.02Z");

        static readonly IBrush[] _brandBrushes =
        [
            CreateBrandBrush(1.25, 3.5),
            CreateBrandBrush(7, 3.5),
            CreateBrandBrush(12.75, 3.5),
            CreateBrandBrush(18.5, 3.5),
            CreateBrandBrush(_brandPlay.Bounds.X, _brandPlay.Bounds.Width)
        ];

        static MusifyIcon()
        {
            AffectsRender<MusifyIcon>(KindProperty, SizeProperty, ForegroundProperty, ArtworkScaleProperty);
            AffectsMeasure<MusifyIcon>(SizeProperty);
        }

        public string Kind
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

        // Colors come from theme resources; the tone is typed so no resource key is stored in Tag.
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

        protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize) => new Avalonia.Size(Size, Size);

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var width = Math.Min(Bounds.Width, Kind == "Brand" ? 40 : Size);
            var height = Math.Min(Bounds.Height, Kind == "Brand" ? 30 : Size);
            Draw(
                context,
                Kind,
                new Rect((Bounds.Width - width) / 2, (Bounds.Height - height) / 2, width, height),
                Foreground,
                ArtworkScale);
        }

        internal static void Draw(
            DrawingContext context,
            string kind,
            Rect bounds,
            IBrush? foreground,
            Vector? artworkScale)
        {
            if (kind == "Brand")
            {
                DrawBrand(context, bounds);
                return;
            }

            if (!_icons.Value.TryGetValue(kind, out var icon))
                return;

            using (context.PushTransform(CreateFitTransform(bounds, icon.Width, icon.Height)))
            {
                foreach (var geometry in icon.Paths)
                {
                    var center = geometry.Bounds.Center;
                    var pathScale = artworkScale ?? new Vector(1, 1);

                    using (context.PushTransform(Matrix.CreateTranslation(-center.X, -center.Y) *
                        Matrix.CreateScale(pathScale.X, pathScale.Y) * Matrix.CreateTranslation(center.X, center.Y)))
                        context.DrawGeometry(foreground, null, geometry);
                }
            }
        }

        static void DrawBrand(DrawingContext context, Rect bounds)
        {
            using (context.PushTransform(CreateFitTransform(bounds, BrandWidth, BrandHeight)))
            {
                context.DrawRectangle(_brandBrushes[0], null, new Rect(1.25, 11, 3.5, 5), 1.75, 1.75);
                context.DrawRectangle(_brandBrushes[1], null, new Rect(7, 9, 3.5, 9), 1.75, 1.75);
                context.DrawRectangle(_brandBrushes[2], null, new Rect(12.75, 6, 3.5, 15), 1.75, 1.75);
                context.DrawRectangle(_brandBrushes[3], null, new Rect(18.5, 3, 3.5, 21), 1.75, 1.75);
                context.DrawGeometry(_brandBrushes[4], null, _brandPlay);
            }
        }

        static Matrix CreateFitTransform(Rect bounds, double width, double height)
        {
            var scale = Math.Min(bounds.Width / width, bounds.Height / height);

            return Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(
                bounds.X + (bounds.Width - width * scale) / 2,
                bounds.Y + (bounds.Height - height * scale) / 2);
        }

        static IReadOnlyDictionary<string, IconData> LoadIcons()
        {
            using var stream = AssetLoader.Open(new Uri("avares://Musify.Native/Assets/Icons/Icons.json"));
            using var document = JsonDocument.Parse(stream);

            return document.RootElement.EnumerateObject().ToDictionary(item => item.Name, item => new IconData(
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
