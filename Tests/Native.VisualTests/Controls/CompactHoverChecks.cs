using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Shared.Components;

namespace Native.VisualTests.Controls
{
    /// <summary>
    /// The web's compact lists (max 1024 px) have no row hover. Hovering a row's title button must not paint a
    /// partial background in any compact table or list.
    /// </summary>
    internal static class CompactHoverChecks
    {
        public static void Run()
        {
            foreach (var width in new[] { 390, 768 })
            {
                Check(width, "Favorites");
                Check(width, "Collection");
                Check(width, "Music");
            }

            Console.WriteLine("PASS: Compact lists show no partial hover background on title buttons.");
        }

        private static void Check(int width, string page)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = width, Height = 844, Content = view };
            window.Show();
            VisualHarness.Pump(window);

            if (page == "Collection")
                fixture.ViewModel.Library.Playlists[0].OpenCommand.ExecuteAsync().GetAwaiter().GetResult();
            else
                VisualHarness.Navigate(view, width, page);
            VisualHarness.Pump(window);

            var host = view.FindControl<ContentControl>("PageHost")!;
            var buttons = host.GetVisualDescendants().OfType<Button>()
                .Where(button => button.IsEffectivelyVisible && button.Bounds.Width > 80 && button.Bounds.Height > 30 &&
                                 (button.Classes.Contains("mobile-track-main") || button.Classes.Contains("music-track") ||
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
            var brush = presenter.Background as ISolidColorBrush;
            if (brush != null && brush.Color.A != 0)
                throw new InvalidOperationException($"{page} at {width}px paints a hover background {brush.Color} on its title button.");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }
}
