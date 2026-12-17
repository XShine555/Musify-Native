using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Shared.Components.PlayBack;

namespace Musify.Native.VisualTests.Pages.Player
{
    static class QueueChecks
    {
        static readonly string[] _desktopOnlyNames =
        [
            "DesktopHeader",
            "DesktopCurrentTrackHost",
            "QueueDivider",
            "UpNextDesktopText",
            "EmptyQueueHost"
        ];

        static readonly string[] _mobileOnlyNames =
        [
            "MobileHeader",
            "MobileNowPlayingLabel",
            "MobileCurrentTrackHost",
            "UpNextMobileText"
        ];

        public static void Run(string directory)
        {
            foreach (var width in new[] { 390, 768, 1025, 1200, 1360 })
                RunWidth(width, directory);
        }

        static void RunWidth(int width, string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);

            fixture.ViewModel.Library.MyTracks.First(track => track.Title == "Raging Wolf").PlayCommand.ExecuteAsync(null)
                .CompleteSynchronously();
            VisualHarness.Pump(window);

            var queueButton = view.FindControl<PlayerBar>("PlayerBar")!.FindControl<Button>("QueueButton")!;
            VisualHarness.Click(queueButton);
            WaitForQueueMotion(window);
            VisualHarness.Capture(window, directory, $"native-queue-open-{width}");

            var visiblePanels = view.GetVisualDescendants().OfType<QueuePanel>()
                .Where(panel => panel.IsEffectivelyVisible)
                .ToList();
            if (visiblePanels.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Exactly one queue panel must be visible at {width}px, found {visiblePanels.Count}.");
            }

            var panel = visiblePanels[0];
            var isCompact = width <= 1024;
            var hiddenNames = isCompact ? _desktopOnlyNames : _mobileOnlyNames;
            var shownNames = isCompact ? _mobileOnlyNames : _desktopOnlyNames;
            foreach (var name in hiddenNames)
            {
                if (panel.FindControl<Control>(name)!.IsEffectivelyVisible)
                    throw new InvalidOperationException($"Queue part '{name}' must be hidden at {width}px.");
            }

            foreach (var name in shownNames)
            {
                if (!panel.FindControl<Control>(name)!.IsEffectivelyVisible)
                    throw new InvalidOperationException($"Queue part '{name}' must be visible at {width}px.");
            }

            Console.WriteLine($"PASS: Queue shows one panel with only {(isCompact ? "mobile" : "desktop")} parts at {width}px.");
            VisualHarness.Close(window, view);
        }

        static void WaitForQueueMotion(Avalonia.Controls.Window window)
        {
            var started = Environment.TickCount64;
            while (Environment.TickCount64 - started < 700)
            {
                Dispatcher.UIThread.RunJobs();
                VisualHarness.Pump(window);
                Thread.Sleep(10);
            }
        }
    }
}
