using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;

namespace Native.Tests.Visual;

/// <summary>Reports, per page, whether a ScrollViewer has more content than its viewport.</summary>
internal static class ScrollExtentChecks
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
                Pump(window);
                Program.Navigate(view, width, page);
                Pump(window);
                var host = view.FindControl<ContentControl>("PageHost")!;
                foreach (var scroll in host.GetVisualDescendants().OfType<ScrollViewer>())
                    Console.WriteLine($"{state} {page} {width}: extent={scroll.Extent.Height:0.#} viewport={scroll.Viewport.Height:0.#} overflow={scroll.Extent.Height - scroll.Viewport.Height:0.#} name={scroll.Name}");
                if (host.Content is Native.Features.Home.HomePage home && home.FindControl<StackPanel>("PageContent") is { } content)
                    foreach (var child in content.Children)
                        Console.WriteLine($"    child {child.GetType().Name} {(child as Control)?.Name} visible={child.IsVisible} h={child.Bounds.Height:0.#}");
                window.Close();
                view.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }
}
