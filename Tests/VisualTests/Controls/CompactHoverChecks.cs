using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Styles;
using SkiaSharp;

namespace Musify.Native.VisualTests.Controls
{
    static class CompactHoverChecks
    {
        const string WholeRowClass = "compact-track-row";

        public static void Run()
        {
            foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
            {
                CheckButtonHover(theme, new Button { Classes = { "icon-button" }, Width = 42, Height = 42 });
                CheckButtonHover(theme, new Button { Classes = { "icon-button" }, Width = 40, Height = 40 });
                CheckButtonHover(theme, new Button { Classes = { "table-action", "music-row-action" } });
            }

            foreach (var width in new[] { 390, 768 })
            {
                Check(width, "Favorites");
                Check(width, "Collection");
                Check(width, "Music");
            }

            Console.WriteLine("PASS: Icon and table actions have rounded hover highlights in both themes.");
            Console.WriteLine("PASS: Compact lists show no partial hover background on title buttons.");
        }

        static void CheckButtonHover(ThemeVariant theme, Button button)
        {
            var backdrop = theme == ThemeVariant.Dark ? Colors.Black : Colors.White;
            var panel = new Grid { Background = new SolidColorBrush(backdrop), Children = { button } };
            button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
            var window = new Window { Width = 180, Height = 100, Content = panel, RequestedThemeVariant = theme };
            if (Application.Current is Musify.Native.App.App app && !app.AreAnimationsEnabled)
                window.Styles.Add(new MotionStyles());

            window.Show();
            VisualHarness.Pump(window);

            var presenter = button.GetVisualDescendants().OfType<ContentPresenter>().Single();
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)
                ?? throw new InvalidOperationException("The hover button is outside the window.");
            var hoverResource = button.Classes.Contains("table-action")
                ? "Musify.Brush.Background.OnRaised"
                : "Musify.Brush.Background.Hover";
            if (!button.TryFindResource(hoverResource, theme, out var resource) || resource is not ISolidColorBrush hover)
                throw new InvalidOperationException($"Could not resolve {hoverResource} for {theme}.");

            const int cornerInset = 3;
            var corner = button.TranslatePoint(new Point(cornerInset, cornerInset), window)
                ?? throw new InvalidOperationException("The hover button corner is outside the window.");

            foreach (var position in new[] { point, new Point(1, 1), point, new Point(1, 1) })
            {
                window.MouseMove(position);
                VisualHarness.Pump(window);

                var expected = position == point ? hover.Color : Colors.Transparent;
                if (presenter.Background is not ISolidColorBrush brush || brush.Color != expected)
                    throw new InvalidOperationException(
                        $"{theme} button hover shows {presenter.Background}; expected {expected}.");

                if (position == point)
                    CheckRoundedHighlight(window, point, corner, backdrop, hover.Color);
            }

            window.Close();
        }

        static void CheckRoundedHighlight(Window window, Point center, Point corner, Color backdrop, Color hover)
        {
            var size = new PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height);
            using var capture = new RenderTargetBitmap(size, new Vector(96, 96));
            capture.Render(window);
            using var stream = new MemoryStream();
            capture.Save(stream, PngBitmapEncoderOptions.Default);
            stream.Position = 0;
            using var image = SKBitmap.Decode(stream);

            if (image.GetPixel((int)center.X, (int)center.Y) != new SKColor(hover.R, hover.G, hover.B, hover.A)
                || image.GetPixel((int)corner.X, (int)corner.Y) != new SKColor(backdrop.R, backdrop.G, backdrop.B))
                throw new InvalidOperationException("The hover highlight must fill the button center and leave its corner clear.");
        }

        static void Check(int width, string page)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = width, Height = 844, Content = view };
            window.Show();
            VisualHarness.Pump(window);

            if (page == "Collection")
                fixture.ViewModel.Catalog.Playlists[0].OpenCommand.ExecuteAsync(null).CompleteSynchronously();
            else
                VisualHarness.Navigate(view, width, page);
            VisualHarness.Pump(window);

            var host = view.FindControl<ContentControl>("PageHost")!;
            var buttons = host.GetVisualDescendants().OfType<Button>()
                .Where(button => button.IsEffectivelyVisible && button.Bounds.Width > 80 && button.Bounds.Height > 30 &&
                                 (button.Classes.Contains("mobile-track-main") || button.Classes.Contains(WholeRowClass) ||
                                  button.Classes.Contains("music-track") ||
                                  (button.Classes.Contains("track-table-row") && button.Classes.Contains("in-row"))))
                .ToArray();
            if (buttons.Length == 0)
                throw new InvalidOperationException($"No compact row button found on {page} at {width}px.");

            var target = buttons[0];
            var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
            window.MouseMove(center);
            VisualHarness.Pump(window);

            if (!target.IsPointerOver)
                throw new InvalidOperationException($"The headless pointer did not hover the {page} row at {width}px.");

            var presenter = target.GetVisualDescendants().OfType<ContentPresenter>().First();
            if (target.Classes.Contains(WholeRowClass))
                CheckWholeRow(target, width, page);
            else if (presenter.Background is ISolidColorBrush brush && brush.Color.A != 0)
                throw new InvalidOperationException($"{page} at {width}px paints a hover background {brush.Color} on its title button.");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void CheckWholeRow(Button row, int width, string page)
        {
            var container = row.GetVisualAncestors().OfType<ContentPresenter>().First();
            var rowWidth = row.Bounds.Width + row.Margin.Left + row.Margin.Right;
            if (Math.Abs(rowWidth - container.Bounds.Width) > 1)
                throw new InvalidOperationException($"{page} at {width}px highlights only part of the row.");
        }
    }
}
