using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Shared.Components;

namespace Native.Tests.Visual;

/// <summary>Both halves of the player progress track must stay painted in every pointer state.</summary>
internal static class ProgressTrackChecks
{
    public static void Run(string directory)
    {
        using var fixture = new VisualFixture(VisualState.Filled);
        var view = new MainView(fixture.Composition);
        var window = new Window { Width = 1360, Height = 844, Content = view };
        window.Show();
        Pump(window);
        fixture.ViewModel.Library.MyTracks.First(track => track.Title == "Raging Wolf").PlayCommand.ExecuteAsync().GetAwaiter().GetResult();
        Pump(window);
        var slider = view.FindControl<PlayerBar>("PlayerBar")!.FindControl<PlaybackRange>("ProgressSlider")!;

        Report("rest", slider);
        var left = slider.TranslatePoint(new Point(slider.Bounds.Width * 0.3, slider.Bounds.Height / 2), window)!.Value;
        var right = slider.TranslatePoint(new Point(slider.Bounds.Width * 0.8, slider.Bounds.Height / 2), window)!.Value;
        window.MouseMove(left);
        Pump(window);
        Report("hover-left", slider);
        window.MouseMove(right);
        Pump(window);
        Report("hover-right", slider);
        window.MouseDown(right, MouseButton.Left);
        Pump(window);
        Report("pressed", slider);
        window.MouseUp(right, MouseButton.Left);
        Pump(window);
        Report("released", slider);
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Pump(window);
        Report("light", slider);
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        Pump(window);
        Report("dark-again", slider);
        view.FindControl<PlayerBar>("PlayerBar")!.IsEnabled = false; Pump(window); Report("disabled", slider);
        Program.Capture(window, directory, "native-progress-track");
        window.Close();
        view.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private static void Report(string state, PlaybackRange slider)
    {
        var parts = slider.GetVisualDescendants().OfType<RepeatButton>()
            .Select(button => (button.Bounds.Width, Fill: (button.GetVisualDescendants().OfType<Border>().FirstOrDefault()?.Background as ISolidColorBrush)?.Color.ToString() ?? "none"))
            .ToArray();
        Console.WriteLine($"{state}: value={slider.Value:0.0}/{slider.Maximum:0.0} enabled={slider.IsEnabled} " +
                          string.Join(" | ", parts.Select(part => $"w={part.Width:0} fill={part.Fill}")));
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }
}
