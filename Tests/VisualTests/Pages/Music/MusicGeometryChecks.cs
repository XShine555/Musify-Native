using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Music;

namespace Musify.Native.VisualTests.Pages.Music
{
    static class MusicGeometryChecks
    {
        public static void Run(string directory)
        {
            foreach (var width in new[] { 1360, 1025, 1920 })
            {
                using var fixture = new VisualFixture(VisualState.Filled);
                var view = new MainView(fixture.Composition);
                var window = new Window { Width = width, Height = 844, Content = view };
                window.Show();
                VisualHarness.Pump(window);
                Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Catalog.MyTracks.Count > 0);
                var customTracks = Enumerable.Range(1, 12)
                    .Select(index => new TrackViewModel(
                        new Track(
                            Guid.NewGuid(),
                            index == 12 ? new string('L', 200) : $"Geometry fixture song {index}",
                            "A Fixture Artist", TrackAudioStatus.Completed, 241, 0, TimeProvider.System.GetUtcNow().UtcDateTime, TimeProvider.System.GetUtcNow().UtcDateTime, "layout-sample",
                            ["Alternative rock", "Dream pop", "Electronic", "Indie", "Latin urban", "Synthpop"],
                            IsExplicit: false),
                        new InertViewModelActions(),
                        new TrackRowOptions(IsLiked: false, Cover: null, QueueEntryId: null)))
                    .ToArray();
                foreach (var track in customTracks)
                    fixture.ExtraOwnedTracks.Add(track.Track);
                VisualHarness.Navigate(view, width, "Music");
                Wait(window, () => !fixture.ViewModel.Music.IsLoading && fixture.ViewModel.Music.DisplayedTracks.Count > 12);
                VisualHarness.Pump(window);

                var page = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                Check(page.FindControl<Grid>("MusicWideHeader")!.IsVisible,
                    $"{width}px music shows the shared desktop headings");
                var searchWidth = page.FindControl<Border>("SongFilterSurface")!.Bounds.Width;
                Check(searchWidth >= 200 && searchWidth <= 480,
                    $"{width}px music search stays between the web minimum and flex basis");

                var custom = customTracks[^1];
                var scroll = page.FindControl<ScrollViewer>("DesktopMusicScroll")!;
                var wheelPoint = scroll.TranslatePoint(
                    new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                    window)!.Value;
                for (var attempt = 0;
                     attempt < 40 && scroll.Offset.Y < scroll.Extent.Height - scroll.Viewport.Height - 1;
                     attempt++)
                {
                    window.MouseWheel(wheelPoint, new Vector(0, -480), RawInputModifiers.None);
                    VisualHarness.Pump(window);
                }

                Check(scroll.Offset.Y >= scroll.Extent.Height - scroll.Viewport.Height - 1,
                    $"{width}px pointer wheel reaches the final song in the long list");

                var row = page.GetVisualDescendants().OfType<Grid>()
                    .Single(grid => grid.Name == "MusicTrackRow"
                                    && (grid.DataContext as TrackViewModel)?.Id == custom.Id);
                var summary = row.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == "MusicTrackWideSummary");
                Check(summary.IsEffectivelyVisible, $"{width}px row uses the correct layout for its content width");
                CheckCellsDoNotOverlap(summary, $"{width}px song row cells do not overlap");

                var edit = row.GetVisualDescendants().OfType<Button>()
                    .Single(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled &&
                        Avalonia.Automation.AutomationProperties.GetName(button) == UiText.EditSong);
                PageInteractionChecks.Click(window, edit);
                var editor = view.GetVisualDescendants().OfType<TrackEditorPage>()
                    .Single(control => control.IsEffectivelyVisible);
                var card = editor.GetVisualDescendants().OfType<Border>()
                    .Single(border => border.Classes.Contains("edit-dialog-card"));
                Check(card.Bounds.Width == 560 && summary.IsEffectivelyVisible,
                    $"{width}px opens a 560 pixel song dialog above the read-only row");
                VisualHarness.Capture(window, directory, $"native-music-song-dialog-{width}x844");

                var title = editor.FindControl<TextBox>("SongTitleInput")!;
                PageInteractionChecks.Click(window, title);
                title.SelectAll();
                window.KeyTextInput("Unsaved geometry draft");
                VisualHarness.Pump(window);
                Check(title.Text == "Unsaved geometry draft", $"{width}px song dialog accepts an unsaved title");

                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                VisualHarness.Pump(window);

                page = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                row = page.GetVisualDescendants().OfType<Grid>()
                    .Single(grid => grid.Name == "MusicTrackRow"
                                    && (grid.DataContext as TrackViewModel)?.Id == custom.Id);
                scroll = page.FindControl<ScrollViewer>("DesktopMusicScroll")!;
                Check(!view.GetVisualDescendants().OfType<TrackEditorPage>().Any(control => control.IsEffectivelyVisible) &&
                      row.IsEffectivelyVisible && custom.Title == new string('L', 200),
                    $"{width}px cancellation discards the unsaved title and restores its row");

                CheckWideRowPlayBack(window, page, fixture.ViewModel, scroll);

                VisualHarness.Capture(window, directory, $"native-music-geometry-{width}x844");
                window.Close();
                view.DisposeAsync().CompleteSynchronously();
            }
        }

        static void Wait(Window window, Func<bool> ready)
        {
            var started = Environment.TickCount64;
            do
            {
                VisualHarness.Pump(window);
                if (ready())
                    return;
                Thread.Sleep(10);
            } while (Environment.TickCount64 - started < 5000);

            throw new TimeoutException("Music geometry fixture did not become ready.");
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        static void CheckCellsDoNotOverlap(Grid summary, string message)
        {
            var cells = summary.Children.OfType<Control>()
                .Where(control => control.IsVisible && control.Bounds.Width > 0 && !control.Classes.Contains("row-hover"))
                .Select(control => (Control: control, Position: control.TranslatePoint(default, summary)!.Value))
                .OrderBy(cell => cell.Position.X)
                .ToArray();
            for (var index = 1; index < cells.Length; index++)
            {
                var priorRight = cells[index - 1].Position.X + cells[index - 1].Control.Bounds.Width;
                Check(cells[index].Position.X >= priorRight - 1, message);
            }
        }

        static void CheckWideRowPlayBack(Window window, MusicPage page, TestViewModels viewModel,
            ScrollViewer scroll)
        {
            var wheelPoint = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            for (var attempt = 0; attempt < 40 && scroll.Offset.Y > 1; attempt++)
            {
                window.MouseWheel(wheelPoint, new Vector(0, 480), RawInputModifiers.None);
                VisualHarness.Pump(window);
            }

            var track = viewModel.Catalog.MyTracks[0];
            var row = FindWideSummary(page, track.Id);
            var title = row.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == track.Title);
            PageInteractionChecks.Click(window, title);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == track.Id);
            Check(viewModel.Player.CurrentTrack?.Id == track.Id,
                "Wide song title pointer playback uses the fixture player");

            var secondTrack = viewModel.Catalog.MyTracks[1];
            var secondRow = FindWideSummary(page, secondTrack.Id);
            secondRow.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == secondTrack.Id);
            Check(viewModel.Player.CurrentTrack?.Id == secondTrack.Id, "Wide song row Enter playback uses keyboard input");

            var delete = row.GetVisualDescendants().OfType<Button>()
                .Single(button => Avalonia.Automation.AutomationProperties.GetName(button) == UiText.DeleteSong);
            PageInteractionChecks.Click(window, delete);
            Check(viewModel.Player.CurrentTrack?.Id == secondTrack.Id,
                "Clicking the disabled delete action does not play the song row");

            PageInteractionChecks.Click(window, title);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == track.Id);
            secondRow.Focus();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == secondTrack.Id);
            Check(viewModel.Player.CurrentTrack?.Id == secondTrack.Id, "Wide song row Space playback uses keyboard input");
        }

        static Grid FindWideSummary(MusicPage page, Guid trackId) => page.GetVisualDescendants().OfType<Grid>()
            .Single(grid => grid.Name == "MusicTrackWideSummary"
                            && (grid.DataContext as TrackViewModel)?.Id == trackId);
    }
}
