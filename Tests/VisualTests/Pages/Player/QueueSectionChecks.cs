using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Player;
using Musify.Native.Shared.Components.PlayBack;
using Musify.Native.Shell;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests.Pages.Player
{
    static class QueueSectionChecks
    {
        const int MaximumScrollAttempts = 200;

        const int ScrollAttemptMilliseconds = 10;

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
            var titles = GetVisibleTitles(panel);
            Check(titles.Take(2).SequenceEqual(["Next in queue", "Next from: Night drive"]),
                $"The queue shows its section titles at {width}px, found '{string.Join(", ", titles)}'");
            VisualHarness.Capture(window, directory, $"native-queue-sections-{width}");

            DragAbove(window, panel, "Context 2", "Manual 1", FindHandle);
            CheckMove(queue, "Context 2", "Manual 1", $"with the handle at {width}px");
            panel.FindControl<ScrollViewer>("QueueScrollViewer")!.Offset = new Vector(0, 40);
            VisualHarness.Pump(window);
            DragAbove(window, panel, "Context 2", "Manual 1", FindRow, () =>
            {
                Check(OverlayLayer.GetOverlayLayer(panel)!.Children.OfType<Border>()
                    .Any(line => line.Classes.Contains("queue-drop-line") && line.IsVisible),
                    $"A line shows where the row would land at {width}px");
                var ghost = OverlayLayer.GetOverlayLayer(panel)!.Children.OfType<Image>().Single();
                var row = FindRow(panel, "Manual 1");
                Check(Math.Abs(GetCenter(ghost, window).Y - row.TranslatePoint(default, window)!.Value.Y) < row.Bounds.Height / 2,
                    $"The picture of the row follows the pointer at {width}px");
                VisualHarness.Capture(window, directory, $"native-queue-drag-{width}");
            });
            CheckMove(queue, "Context 2", "Manual 1", $"from the row at {width}px");
            Check(!OverlayLayer.GetOverlayLayer(panel)!.Children.OfType<Border>().Any(line => line.Classes.Contains("queue-drop-line")),
                $"The drop removes the line at {width}px");
            Check(!queue.Operations.OfType<SelectPlayBackOperation>().Any(), $"Dragging a row does not play it at {width}px");

            Click(window, FindRow(panel, "Context 1"));
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            Check(queue.Operations.OfType<SelectPlayBackOperation>().Single().EntryId == FindEntryId(queue, "Context 1"),
                $"Pressing a row jumps to its song at {width}px");

            panel.FindControl<ScrollViewer>("QueueScrollViewer")!.ScrollToEnd();
            VisualHarness.Pump(window);
            Check(GetVisibleTitles(panel).Contains("Autoplay"), $"The similar songs have their own title at {width}px");
            Check(!panel.GetVisualDescendants().OfType<ToggleButton>().Any(toggle => toggle.Classes.Contains("musify-switch")),
                $"The queue has no switch at {width}px");

            Console.WriteLine($"PASS: Queue sections and reordering work at {width}px.");
            VisualHarness.Close(window, view);
        }

        // The list only creates the rows that fit.
        static string?[] GetVisibleTitles(QueuePanel panel) =>
            panel.GetVisualDescendants().OfType<QueueSectionHeader>()
                .Select(header => header.FindControl<TextBlock>("SectionTitle")!.Text)
                .ToArray();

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

        static void CheckMove(DevicePreviewQueue queue, string movedTitle, string targetTitle, string how)
        {
            var move = queue.Operations.OfType<MovePlayBackOperation>().LastOrDefault();
            Check(move?.EntryId == FindEntryId(queue, movedTitle) && move.BeforeEntryId == FindEntryId(queue, targetTitle),
                $"Dragging a context row above a manual one sends its move {how}");
            queue.Operations.Clear();
        }

        static Guid FindEntryId(DevicePreviewQueue queue, string title)
        {
            var trackId = queue.Snapshot.Tracks.Single(track => track.Title == title).Id;

            return queue.Snapshot.State.Items.Single(entry => entry.TrackId == trackId).Id;
        }

        static void DragAbove(
            Window window,
            QueuePanel panel,
            string movedTitle,
            string targetTitle,
            Func<QueuePanel, string, Control> findGrip,
            Action? beforeDrop = null)
        {
            var scrollViewer = panel.FindControl<ScrollViewer>("QueueScrollViewer")!;
            var start = GetCenter(findGrip(panel, movedTitle), window);
            window.MouseDown(start, MouseButton.Left);

            // Holding the row at the top edge scrolls the list back to its start.
            window.MouseMove(scrollViewer.TranslatePoint(new Point(scrollViewer.Bounds.Width / 2, 1), window)!.Value, RawInputModifiers.LeftMouseButton);
            for (var attempt = 0; attempt < MaximumScrollAttempts && scrollViewer.Offset.Y > 0; attempt++)
            {
                Thread.Sleep(ScrollAttemptMilliseconds);
                VisualHarness.Pump(window);
            }

            Check(scrollViewer.Offset.Y == 0, "Holding a dragged row at the top edge scrolls the queue");
            var target = FindRow(panel, targetTitle);
            var end = target.TranslatePoint(new Point(target.Bounds.Width / 2, 2), window)!.Value;
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            VisualHarness.Pump(window);
            beforeDrop?.Invoke();
            window.MouseUp(end, MouseButton.Left);
            VisualHarness.Pump(window);
        }

        static void Click(Window window, Control control)
        {
            var center = GetCenter(control, window);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
        }

        static Point GetCenter(Control control, Window window) =>
            control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

        static Control FindHandle(QueuePanel panel, string title) => FindInRow<Border>(panel, title, "queue-drag-handle");

        static Control FindRow(QueuePanel panel, string title) => FindInRow<Button>(panel, title, "track-table-row");

        static TControl FindInRow<TControl>(QueuePanel panel, string title, string className) where TControl : Control =>
            panel.GetVisualDescendants().OfType<TControl>().First(control =>
                control.Classes.Contains(className) && control.DataContext is TrackViewModel track && track.Title == title);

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
                IsPlaying: false);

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
