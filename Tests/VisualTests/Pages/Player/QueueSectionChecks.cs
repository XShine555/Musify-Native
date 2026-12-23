using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Settings;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Player;
using Musify.Native.Shared.Components.PlayBack;
using Musify.Native.Shell;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests.Pages.Player
{
    static class QueueSectionChecks
    {
        public static void Run(string directory)
        {
            foreach (var width in new[] { 390, 1360 })
                RunPanel(width, directory);

            RunNowPlaying(directory);
        }

        static void RunPanel(int width, string directory)
        {
            var queue = new DevicePreviewQueue(CreateSnapshot());
            using var fixture = new VisualFixture(VisualState.Filled, queue);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Click(view.FindControl<PlayerBar>("PlayerBar")!.FindControl<Button>("QueueButton")!);
            WaitForMotion(window);

            var panel = view.GetVisualDescendants().OfType<QueuePanel>().Single(candidate => candidate.IsEffectivelyVisible);
            var headers = panel.GetVisualDescendants().OfType<QueueSectionHeader>()
                .Select(header => header.FindControl<TextBlock>("SectionTitle")!.Text)
                .ToArray();
            Check(headers.SequenceEqual(["Next in queue", "Next from: Night drive"]),
                $"The queue shows its section titles at {width}px, found '{string.Join(", ", headers)}'");
            VisualHarness.Capture(window, directory, $"native-queue-sections-{width}");

            DragAbove(window, panel, "Context 2", "Manual 1");
            Check(queue.Operations.OfType<MovePlayBackOperation>().Any(),
                $"Dragging a context row above a manual one sends a move at {width}px");

            panel.FindControl<ScrollViewer>("QueueScrollViewer")!.ScrollToEnd();
            VisualHarness.Pump(window);
            var autoplay = panel.GetVisualDescendants().OfType<QueueAutoplayHeader>().Single()
                .FindControl<ToggleButton>("AutoplaySwitch")!;
            Check(autoplay.IsChecked == true, "The autoplay switch follows the queue");
            VisualHarness.Click(autoplay);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            Check(queue.Operations.OfType<SettingsPlayBackOperation>()
                    .Any(operation => operation.Changes.Contains(new AutoplayPlayBackSetting(Autoplay: false))),
                "The autoplay switch sends its setting");

            Console.WriteLine($"PASS: Queue sections, reordering and the autoplay switch work at {width}px.");
            VisualHarness.Close(window, view);
        }

        static void RunNowPlaying(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled, new DevicePreviewQueue(CreateSnapshot()));
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, 390);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            var cover = view.FindControl<PlayerBar>("PlayerBar")!.FindControl<Border>("CurrentCover")!;
            var center = cover.TranslatePoint(new Point(cover.Bounds.Width / 2, cover.Bounds.Height / 2), window)!.Value;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            WaitForMotion(window);

            var list = view.GetVisualDescendants().OfType<NowPlayingPage>().Single().FindControl<ItemsControl>("UpcomingList")!;
            list.BringIntoView();
            VisualHarness.Pump(window);
            Check(list.GetVisualDescendants().OfType<QueueSectionHeader>().Any(), "The full-screen player shows the queue sections");
            VisualHarness.Capture(window, directory, "native-now-playing-queue-sections-390");

            Console.WriteLine("PASS: The full-screen player shows the queue sections.");
            VisualHarness.Close(window, view);
        }

        static void DragAbove(Window window, QueuePanel panel, string movedTitle, string targetTitle)
        {
            var handle = FindHandle(panel, movedTitle);
            var target = FindHandle(panel, targetTitle);
            var start = handle.TranslatePoint(new Point(handle.Bounds.Width / 2, handle.Bounds.Height / 2), window)!.Value;
            var end = target.TranslatePoint(new Point(target.Bounds.Width / 2, 0), window)!.Value;

            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end);
            window.MouseUp(end, MouseButton.Left);
            VisualHarness.Pump(window);
        }

        static Border FindHandle(QueuePanel panel, string title) =>
            panel.GetVisualDescendants().OfType<Border>().First(border =>
                border.Classes.Contains("queue-drag-handle") && border.DataContext is TrackViewModel track && track.Title == title);

        static PlayBackSnapshot CreateSnapshot()
        {
            var rows = new[]
            {
                CreateRow("Now playing", PlayBackQueueSection.Context),
                CreateRow("Manual 1", PlayBackQueueSection.Manual),
                CreateRow("Context 1", PlayBackQueueSection.Context),
                CreateRow("Context 2", PlayBackQueueSection.Context),
                CreateRow("Similar 1", PlayBackQueueSection.Autoplay),
                CreateRow("Similar 2", PlayBackQueueSection.Autoplay)
            };
            var state = new PlayBackState(
                rows.Select(row => row.Entry).ToArray(),
                rows[0].Entry.Id,
                new AlbumPlayBackContext(Guid.NewGuid()),
                Shuffle: false,
                PlayBackRepeatMode.Off,
                ActiveDeviceId: null,
                UpdatedAt: null,
                PositionSeconds: 0,
                PositionRevision: 0,
                IsPlaying: false)
            {
                IsAutoplayEnabled = true
            };

            return new PlayBackSnapshot(1, state, rows.Select(row => row.Track).ToArray()) { ContextTitle = "Night drive" };
        }

        sealed record PreviewRow(PlayBackQueueEntry Entry, PlayBackTrack Track);

        static PreviewRow CreateRow(string title, PlayBackQueueSection section)
        {
            var track = new PlayBackTrack(Guid.NewGuid(), title, "Musify", VisualFixture.LayoutUserId, 180);
            var entry = new PlayBackQueueEntry(Guid.NewGuid(), track.Id, null, 0, PlayBackEntryOrigin.Track) { Section = section };

            return new PreviewRow(entry, track);
        }

        static void WaitForMotion(Window window)
        {
            var started = Environment.TickCount64;
            while (Environment.TickCount64 - started < 700)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(10);
            }
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
