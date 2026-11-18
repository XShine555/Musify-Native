using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Shared.Components;
using Native.Features.Player;

namespace Native.Tests.Visual;

internal static class NowPlayingChecks
{
    /// <summary>Renders the player bar with every control disabled (another device owns playback).</summary>
    private static void CaptureDisabledPlayer(string directory)
    {
        using var fixture = new VisualFixture(VisualState.Filled);
        var view = new MainView(fixture.Composition);
        var window = new Window { Width = 1360, Height = 844, Content = view };
        window.Show();
        Pump(window);
        fixture.ViewModel.Library.MyTracks.First(track => track.Title == "Raging Wolf").PlayCommand.ExecuteAsync().GetAwaiter().GetResult();
        Pump(window);
        view.FindControl<PlayerBar>("PlayerBar")!.IsEnabled = false;
        Pump(window);
        Program.Capture(window, directory, "native-player-disabled-1360");
        window.Close();
        view.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    public static void Run(string directory)
    {
        CaptureDisabledPlayer(directory);
        foreach (var width in new[] { 390, 768, 1360 })
            RunWidth(width, directory);
    }

    private static void RunWidth(int width, string directory)
    {
        using var fixture = new VisualFixture(VisualState.Filled);
        var view = new MainView(fixture.Composition);
        var window = new Window { Width = width, Height = 844, Content = view };
        window.Show();
        Pump(window);
        fixture.ViewModel.Library.MyTracks.First(track => track.Title == "Raging Wolf").PlayCommand.ExecuteAsync().GetAwaiter().GetResult();
        Pump(window);

        var cover = view.FindControl<PlayerBar>("PlayerBar")!.FindControl<Border>("CurrentCover")!;
        var center = cover.TranslatePoint(new Avalonia.Point(cover.Bounds.Width / 2, cover.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Pump(window);

        var page = view.GetVisualDescendants().OfType<NowPlayingPage>().SingleOrDefault()
            ?? throw new InvalidOperationException($"Clicking the player cover did not open Now playing at {width}px.");
        if (view.FindControl<PlayerBar>("PlayerBar")!.IsVisible)
            throw new InvalidOperationException("The shell must be hidden while Now playing is open.");
        Program.Capture(window, directory, $"native-now-playing-{width}");

        page.FocusBackButton();
        Pump(window);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Pump(window);
        if (view.GetVisualDescendants().OfType<NowPlayingPage>().Any())
            throw new InvalidOperationException("Escape did not close Now playing.");
        Console.WriteLine($"PASS: Now playing opens from the player cover and closes with Escape at {width}px.");
        window.Close();
        view.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }
}
