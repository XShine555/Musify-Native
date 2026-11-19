using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;

namespace Musify.Native.VisualTests.Shell
{
    /// <summary>Reports, per page, whether a ScrollViewer has more content than its viewport.</summary>
    static class ScrollExtentChecks
    {
        public static void Run(VisualState state)
        {
            foreach (var width in new[] { 390, 768, 1360 })
                foreach (var page in new[] { "Home", "Explore" })
                {
                    using var fixture = new VisualFixture(state);
                    var view = new MainView(fixture.Composition);
                    var window = new Window { Width = width, Height = 844, Content = view };
                    window.Show();
                    VisualHarness.Pump(window);

                    VisualHarness.Navigate(view, width, page);
                    VisualHarness.Pump(window);

                    var host = view.FindControl<ContentControl>("PageHost")!;
                    foreach (var scroll in host.GetVisualDescendants().OfType<ScrollViewer>())
                        Console.WriteLine($"{state} {page} {width}: extent={scroll.Extent.Height:0.#} viewport={scroll.Viewport.Height:0.#} overflow={scroll.Extent.Height - scroll.Viewport.Height:0.#} name={scroll.Name}");

                    var home = host.Content as Musify.Native.Features.Home.HomePage;
                    var content = home?.FindControl<StackPanel>("PageContent");
                    if (content != null)
                        foreach (var child in content.Children)
                            Console.WriteLine($"    child {child.GetType().Name} {(child as Control)?.Name} visible={child.IsVisible} h={child.Bounds.Height:0.#}");

                    window.Close();
                    view.DisposeAsync().CompleteSynchronously();
                }
        }
    }
}
