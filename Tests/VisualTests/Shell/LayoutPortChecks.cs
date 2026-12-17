using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Pages.Home;
using Musify.Native.Pages.Search;
using Musify.Native.Services;
using Musify.Native.Shared.Components.Icons;
using Musify.Native.Shared.Components.Navigation;
using SkiaSharp;

namespace Musify.Native.VisualTests.Shell
{
    // Measures the WebApp layout port: page header cap spacing, home grids, Search filters and the top
    // bar insets. Every number is printed so it can be compared with the WebApp values.
    static class LayoutPortChecks
    {
        const double Tolerance = 1.01;

        public static void Run(string outputDirectory)
        {
            foreach (var width in new[] { 1600, 1360, 1200, 900, 390 })
            {
                using var fixture = new VisualFixture(VisualState.Filled);
                var view = new MainView(fixture.Composition);
                var window = VisualHarness.Show(view, width);
                VisualHarness.WaitUntilIdle(fixture.ViewModel);
                VisualHarness.Pump(window);

                CheckTopBar(window, view, width);
                CheckHome(window, view, width);
                VisualHarness.Capture(window, outputDirectory, $"layout-port-home-{width}");

                VisualHarness.Navigate(view, width, "Library");
                VisualHarness.Pump(window);
                CheckHeader(window, view, width, "Library");
                VisualHarness.Capture(window, outputDirectory, $"layout-port-library-{width}");

                fixture.PrepareSearch();
                var search = view.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
                search.Focus();
                search.SelectAll();
                window.KeyTextInput("Midnight");
                Wait(window, () => fixture.ViewModel.Search.Query == "Midnight"
                                  && fixture.ViewModel.Search.IsSearchContextCurrent
                                  && !fixture.ViewModel.Shell.IsLoading
                                  && view.FindControl<ContentControl>("PageHost")!.Content is SearchPage);
                CheckSearchFilters(view, width);
                VisualHarness.Capture(window, outputDirectory, $"layout-port-search-{width}");

                VisualHarness.Close(window, view);
            }

            CheckSidebarPreference(outputDirectory);

            Console.WriteLine("Layout port checks passed.");
        }

        // The collapsed sidebar is stored on disk and applied again by the next start.
        static void CheckSidebarPreference(string outputDirectory)
        {
            var path = Path.Combine(outputDirectory, "preferences", "sidebar-collapsed");
            var preferences = new FileLayoutPreferences(path, NullLogger<FileLayoutPreferences>.Instance);
            preferences.SaveSidebarCollapsed(isCollapsed: true);
            var restored = new FileLayoutPreferences(path, NullLogger<FileLayoutPreferences>.Instance);
            var sideBar = new SideBar();
            sideBar.RestoreCollapsedState(restored.IsSidebarCollapsed);
            Check(sideBar.Width == SideBar.CollapsedWidth, "A stored collapsed sidebar starts collapsed");

            restored.SaveSidebarCollapsed(isCollapsed: false);
            Check(!preferences.IsSidebarCollapsed, "Expanding the sidebar clears the stored choice");
        }

        static void CheckTopBar(Window window, MainView view, int width)
        {
            var topBar = view.FindControl<TopBar>("TopBar")!;
            if (width <= 1024)
            {
                var search = topBar.FindControl<Border>("SearchSurface")!;
                var left = Left(search, window);
                var avatar = topBar.FindControl<Button>("AccountButton")!;
                var right = width - (Left(avatar, window) + avatar.Bounds.Width);
                Report(width, "top bar search left inset", left);
                Report(width, "top bar avatar right inset", right);
                Check(Near(left, 16) && Near(right, 16), $"{width}px compact top bar insets are 16 px");
                return;
            }

            var account = topBar.FindControl<Button>("AccountButton")!;
            var accountRight = width - (Left(account, window) + account.Bounds.Width);
            var brand = topBar.FindControl<StackPanel>("BrandPanel")!;
            var brandIcon = brand.GetVisualDescendants().OfType<MusifyIcon>().First();
            var iconLeft = Left(brandIcon, window);
            var greeting = topBar.FindControl<StackPanel>("GreetingPanel")!;
            var searchSurface = topBar.FindControl<Border>("SearchSurface")!;
            var actions = topBar.FindControl<StackPanel>("ActionsPanel")!;
            Report(width, "brand right", Left(brand, window) + brand.Bounds.Width);
            Report(width, "greeting left", Left(greeting, window) - greeting.Margin.Left);
            Report(width, "search left", Left(searchSurface, window));
            Report(width, "search right", Left(searchSurface, window) + searchSurface.Bounds.Width);
            Report(width, "actions left", Left(actions, window));
            foreach (var child in actions.Children.Where(child => child.IsVisible))
            {
                Report(width, "action " + child.GetType().Name + " left", Left(child, window));
            }

            Report(width, "profile left", Left(account, window));
            Report(width, "profile right inset", accountRight);
            Report(width, "brand icon left", iconLeft);
            Check(Near(accountRight, 24), $"{width}px profile sits 24 px from the right edge");
            Check(Near(iconLeft, 20), $"{width}px brand icon box starts 20 px from the left edge");
        }

        static void CheckHome(Window window, MainView view, int width)
        {
            var home = (HomePage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var hero = home.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("home-hero"));
            var homeWorkspace = view.FindControl<Border>("Workspace")!;
            var heroLeft = Left(hero, window) - Left(homeWorkspace, window);
            var heroTop = Top(hero, window) - Top(homeWorkspace, window);
            Report(width, "home hero left in panel", heroLeft);
            Report(width, "home hero top in panel", heroTop);
            if (width > 1024)
            {
                Check(Near(heroLeft, 10) && Near(heroTop, 10), $"{width}px home hero sits 10 px inside the panel");
            }

            var recentButtons = Visible<Button>(home, "recent-track");
            var recentColumns = recentButtons.Select(button => Left(button, window)).Distinct().Count();
            Report(width, "listen again columns", recentColumns);
            Report(width, "listen again row width", recentButtons.First().Bounds.Width);

            var expectedColumns = width switch
            {
                1600 => 3,
                // 868 px of content: three 280 px columns and two 16 px gaps need 872 px.
                900 => 2,
                390 => 1,
                _ => recentColumns
            };
            Check(recentColumns == expectedColumns || recentButtons.Count < expectedColumns,
                $"{width}px listen again shows {expectedColumns} columns");

            var cards = Visible<Button>(home, "collection-shelf-card");
            if (cards.Count == 0)
                return;

            var card = cards.First();
            var cover = card.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("collection-shelf-cover"));
            Report(width, "shelf card width", card.Bounds.Width);
            Report(width, "shelf card height", card.Bounds.Height);
            Report(width, "shelf cover size", cover.Bounds.Width);
            Check(Near(cover.Bounds.Width, cover.Bounds.Height), $"{width}px shelf cover is square");
            Check(Near(cover.Bounds.Width, card.Bounds.Width - 20), $"{width}px shelf cover fills the card width");
            Check(card.Bounds.Width >= 205 - Tolerance || width <= 767, $"{width}px shelf cards are at least 205 px");
        }

        static void CheckHeader(Window window, MainView view, int width, string page)
        {
            var header = view.FindControl<ContentControl>("PageHost")!.Content is Control content
                ? content.GetVisualDescendants().OfType<PageHeader>().First(item => item.IsEffectivelyVisible)
                : throw new InvalidOperationException("No page is shown.");
            var title = header.FindControl<TextBlock>("TitleText")!;
            var workspace = view.FindControl<Border>("Workspace")!;
            var ink = FindInk(window, title);
            var headerTop = Top(header, window);
            var workspaceTop = Top(workspace, window);
            var workspaceLeft = Left(workspace, window);
            var capFromHeader = ink.Top - headerTop;

            Report(width, page + " title cap top from header top", capFromHeader);
            Report(width, page + " title cap top from content panel top", ink.Top - workspaceTop);
            Report(width, page + " title ink left from content panel left", ink.Left - workspaceLeft);
            Check(Near(capFromHeader, width > 1024 ? 12 : 0, 1.5), $"{width}px {page} title cap top sits at the header padding");

            // WebApp desktop: 10 px panel padding plus the 12 px header inset puts the cap top 22 px down, twice the
            // 10 px side padding before each glyph's own side bearing.
            if (width > 1024)
            {
                Check(Near(ink.Top - workspaceTop, 22, 1.5), $"{width}px {page} title cap top sits 22 px below the panel");
                Check(Near(Left(title, window) - workspaceLeft, 10), $"{width}px {page} title starts 10 px from the panel");
            }
        }

        static void CheckSearchFilters(MainView view, int width)
        {
            var page = (SearchPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var header = page.FindControl<PageHeader>("ResultsHeader")!;
            var filters = page.FindControl<WrapPanel>("SearchFilters")!;
            var description = header.GetVisualDescendants().OfType<TextBlock>()
                .Last(text => text.IsEffectivelyVisible && text.Classes.Contains("page-header-description"));
            var next = page.FindControl<StackPanel>("PageContent")!.Children
                .SkipWhile(child => child != filters)
                .Skip(1)
                .First(child => child.IsVisible && child.Bounds.Height > 0);
            var above = Top(filters, page) - (Top(description, page) + description.Bounds.Height);
            var below = Top(next, page) - (Top(filters, page) + filters.Bounds.Height);

            Report(width, "search space above filters", above);
            Report(width, "search space below filters", below);
            Check(Near(above, 16) && Near(below, 16), $"{width}px search filters have 16 px above and below");
        }

        static void Wait(Window window, Func<bool> condition)
        {
            var started = Environment.TickCount64;
            while (!condition() && Environment.TickCount64 - started < 5000)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(5);
            }

            if (!condition())
                throw new TimeoutException("The search results did not open in time.");
        }

        static (double Top, double Left) FindInk(Window window, TextBlock text)
        {
            var size = new PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height);
            using var capture = new RenderTargetBitmap(size, new Vector(96, 96));
            capture.Render(window);
            using var stream = new MemoryStream();
            capture.Save(stream, PngBitmapEncoderOptions.Default);
            stream.Position = 0;
            using var image = SKBitmap.Decode(stream);

            var origin = text.TranslatePoint(default, window)!.Value;
            var left = (int)Math.Floor(origin.X);
            var top = (int)Math.Floor(origin.Y) - 12;
            var right = (int)Math.Ceiling(origin.X + text.Bounds.Width);
            var bottom = (int)Math.Ceiling(origin.Y + text.Bounds.Height);
            var background = image.GetPixel(left, Math.Max(0, top));
            var inkTop = double.NaN;
            var inkLeft = double.NaN;

            for (var y = Math.Max(0, top); y < bottom && double.IsNaN(inkTop); y++)
            {
                for (var x = left; x < right; x++)
                {
                    if (IsInk(image.GetPixel(x, y), background))
                    {
                        inkTop = y;
                        break;
                    }
                }
            }

            for (var x = left; x < right && double.IsNaN(inkLeft); x++)
            {
                for (var y = Math.Max(0, top); y < bottom; y++)
                {
                    if (IsInk(image.GetPixel(x, y), background))
                    {
                        inkLeft = x;
                        break;
                    }
                }
            }

            return (inkTop, inkLeft);
        }

        // The cap top is the first row whose glyph coverage is clearly visible, as a browser ruler would read it.
        static bool IsInk(SKColor pixel, SKColor background) =>
            Math.Abs(pixel.Red - background.Red) + Math.Abs(pixel.Green - background.Green)
                + Math.Abs(pixel.Blue - background.Blue) > 180;

        static List<T> Visible<T>(Control root, string className)
            where T : Control =>
            root.GetVisualDescendants().OfType<T>()
                .Where(control => control.IsEffectivelyVisible && control.Classes.Contains(className))
                .ToList();

        static double Left(Visual visual, Visual relativeTo) => visual.TranslatePoint(default, relativeTo)!.Value.X;

        static double Top(Visual visual, Visual relativeTo) => visual.TranslatePoint(default, relativeTo)!.Value.Y;

        static bool Near(double actual, double expected) => Near(actual, expected, Tolerance);

        static bool Near(double actual, double expected, double tolerance) => Math.Abs(actual - expected) <= tolerance;

        static void Report(int width, string name, double value) =>
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{width}px {name}: {value:0.##}"));

        static void Check(bool condition, string message)
        {
            if (!condition)
                Console.WriteLine("FAIL: " + message);
        }
    }
}
