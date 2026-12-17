using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Pages.Editors;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.Inputs;

namespace Musify.Native.VisualTests.Pages.Editors
{
    static class UploadAuditChecks
    {
        public static void Run(string directory)
        {
            foreach (var (width, height) in new ViewportSize[] { new ViewportSize(1360, 800), new ViewportSize(1025, 560) })
            {
                using var fixture = new VisualFixture(VisualState.Filled);
                var view = new MainView(fixture.Composition);
                var window = new Window { Width = width, Height = height, Content = view };
                window.Show();
                VisualHarness.Pump(window);
                fixture.ViewModel.Library.Editor.UploadCommand.Execute(null);
                Wait(window,
                    () => (view.FindControl<ContentControl>("PageHost")?.Content as UploadPage)?.Batch?.Drafts.Count == 0
                          && !fixture.ViewModel.Shell.IsLoading,
                    "Upload review opens");

                var page = (UploadPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                var manyGenres = new[]
                {
                    "Pop", "Rock", "Hip hop", "R&B", "Jazz", "Blues", "Classical",
                    "Electronic", "House", "Techno", "Trance", "Dubstep"
                };

                for (var index = 0; index < 30; index++)
                {
                    var title = index == 0 ? new string('L', 200) : $"Stress draft {index + 1}";
                    page.Batch!.Add(new UploadAsset(title + ".mp3", "mp3", "audio/mpeg", 3,
                        () => Task.FromResult<Stream>(new MemoryStream([1, 2, 3]))));
                }

                VisualHarness.Pump(window);

                var firstRow = page.FindControl<ItemsControl>("DraftItems")!.GetVisualDescendants().OfType<Grid>()
                    .First(grid => grid.Classes.Contains("upload-row"));
                Check(!firstRow.GetVisualDescendants().OfType<TextBox>().Any(), "Upload review rows are read-only");
                page.Batch!.Drafts[0].Tags = manyGenres;
                VisualHarness.Pump(window);
                var genres = firstRow.GetVisualDescendants().OfType<TextBlock>()
                    .Single(text => text.Classes.Contains("draft-genres"));

                var review = page.FindControl<ScrollViewer>("ReviewScroll")!;
                Check(review.Extent.Height > review.Viewport.Height, "Stress upload list exceeds its viewport");
                var genreBounds = genres.TranslatePoint(default, window)!.Value;
                var genreBottom = genreBounds.Y + genres.Bounds.Height;
                var genreRight = genreBounds.X + genres.Bounds.Width;
                var rowBounds = firstRow.TranslatePoint(default, window)!.Value;
                var status = firstRow.GetVisualDescendants().OfType<Border>()
                    .Single(border => border.Classes.Contains("draft-status"));
                var statusBounds = status.TranslatePoint(default, window)!.Value;
                Check(genreBottom <= rowBounds.Y + firstRow.Bounds.Height + 1 &&
                      genreRight <= statusBounds.X + 1,
                    "A long genre list fits within the row without overlapping status");

                var originalOffset = review.Offset.Y;
                var wheelPoint = review.TranslatePoint(
                    new Point(review.Bounds.Width / 2, review.Bounds.Height / 2),
                    window)!.Value;
                for (var attempt = 0; attempt < 40 && review.Offset.Y <= originalOffset; attempt++)
                {
                    window.MouseWheel(wheelPoint, new Vector(0, -480), RawInputModifiers.None);
                    VisualHarness.Pump(window);
                }

                Check(review.Offset.Y > originalOffset, "Pointer wheel scrolls through upload drafts");
                for (var attempt = 0;
                     attempt < 80 && review.Offset.Y < review.Extent.Height - review.Viewport.Height - 1;
                     attempt++)
                {
                    window.MouseWheel(wheelPoint, new Vector(0, -480), RawInputModifiers.None);
                    VisualHarness.Pump(window);
                }

                var lastRow = page.FindControl<ItemsControl>("DraftItems")!.GetVisualDescendants().OfType<Grid>()
                    .Where(grid => grid.Classes.Contains("upload-row"))
                    .Last();
                var lastRowBottom = lastRow.TranslatePoint(new Point(0, lastRow.Bounds.Height), window)!.Value.Y;
                var reviewBottom = review.TranslatePoint(new Point(0, review.Bounds.Height), window)!.Value.Y;
                Check(review.Offset.Y >= review.Extent.Height - review.Viewport.Height - 1
                      && lastRowBottom <= reviewBottom + 1,
                    "The final upload draft can be brought into the review viewport");
                var finalAction = lastRow.GetVisualDescendants().OfType<Button>()
                    .Single(button => button.Classes.Contains("draft-remove"));
                Check(width <= 1024
                        ? !finalAction.IsEffectivelyVisible
                        : finalAction.IsEffectivelyVisible && finalAction.Bounds.Width > 0,
                    "The final row keeps its remove action on desktop only");
                Click(window, lastRow);
                Check(page.IsEditorOpen, "Clicking the row opens the final draft editor");

                var editorTitle = page.FindControl<TextBox>("EditorTitle")!;
                Click(window, editorTitle);
                editorTitle.SelectAll();
                window.KeyTextInput("Final row editable");
                VisualHarness.Pump(window);
                Check(editorTitle.Text == "Final row editable", "Final draft title accepts keyboard input");
                Click(window, view.GetVisualDescendants().OfType<Button>()
                    .Single(button => button.Content as string == UiText.SaveChanges));
                Check(!page.IsEditorOpen, "Saving the edited draft closes its editor");

                File.WriteAllText(
                    Path.Combine(directory, $"native-upload-stress-{width}.json"),
                    JsonSerializer.Serialize(new
                    {
                        width,
                        height,
                        draftCount = page.Batch.Drafts.Count,
                        genreCount = manyGenres.Length,
                        rowHeight = firstRow.Bounds.Height,
                        genreHeight = genres.Bounds.Height,
                        reviewViewport = review.Viewport.Height,
                        reviewExtent = review.Extent.Height,
                        finalActionVisible = finalAction.IsEffectivelyVisible
                    }, new JsonSerializerOptions { WriteIndented = true }));

                using (var frame = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96)))
                {
                    frame.Render(window);
                    frame.Save(
                        Path.Combine(directory, $"native-upload-stress-{width}.png"),
                        PngBitmapEncoderOptions.Default);
                }

                window.Close();
                view.DisposeAsync().CompleteSynchronously();
            }

            VerifyFailedDraftRemoval(390, 520);
            VerifyFailedDraftRemoval(1025, 560);
            Console.WriteLine(
                "PASS: Upload review rows open the dialog and keep removal reachable.");
        }

        static void VerifyGenreSelection(Window window, GenrePicker picker)
        {
            var add = picker.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == UiText.AddGenre);
            Click(window, add);
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            VisualHarness.Pump(window);
            Wait(window, () => picker.SelectedGenres.Count == 1,
                "The genre menu accepts keyboard selection after pointer opening");

            var selected = picker.SelectedGenres.Single();
            var nextAdd = picker.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == UiText.AddGenre);
            var menu = (MenuFlyout)nextAdd.Flyout!;
            Check(menu.Items.OfType<MenuItem>()
                      .Any(item => item.Header as string == GenrePicker.DisplayName(selected) && !item.IsEnabled),
                "Selected genres stay visible and disabled in the menu like the Web reference");

            var remove = picker.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == UiTextFormatter.Format(UiText.RemoveTagFormat, GenrePicker.DisplayName(selected)));
            Click(window, remove);
            Check(picker.SelectedGenres.Count == 0, "Pointer removal updates the genre selection");
        }

        static void VerifyFailedDraftRemoval(int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            fixture.ViewModel.Library.Editor.UploadCommand.Execute(null);
            Wait(window, () => (view.FindControl<ContentControl>("PageHost")?.Content as UploadPage)?.Batch?.Drafts.Count == 0
                               && !fixture.ViewModel.Shell.IsLoading,
                "Upload review opens for failed-draft removal");

            var uploadPage = (UploadPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var draft = uploadPage.Batch!.Add(new UploadAsset("Failed upload.mp3", "mp3", "audio/mpeg", 3,
                () => Task.FromResult<Stream>(new MemoryStream([1, 2, 3]))));
            draft.Cover = new UploadAsset("Cover.png", "png", "image/png", 3,
                () => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])));
            draft.Tags = ["Pop"];
            VisualHarness.Pump(window);
            Check(draft.IsReady, "Failure fixture is upload-ready");

            var uploadButton = uploadPage.FindControl<Button>(width <= 1024 ? "MobileUploadButton" : "UploadAllButton")!;
            Click(window, uploadButton);
            Wait(window, () => !uploadPage.Batch.IsBusy && draft.Stage == UploadStage.Error, "Fake API upload failure is surfaced");

            var row = uploadPage.FindControl<ItemsControl>("DraftItems")!.GetVisualDescendants().OfType<Grid>()
                .Single(grid => grid.Classes.Contains("upload-row"));
            var status = row.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("draft-status"));
            Check(status.Classes.Contains("error"), "Failed upload displays semantic error status");

            Button RemoveButton() => row.GetVisualDescendants().OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.Classes.Contains("draft-remove"));

            Check(RemoveButton().IsEnabled, "Failed draft has a reachable remove action");
            Click(window, RemoveButton());
            Check(uploadPage.FindControl<Musify.Native.Shared.Components.Dialogs.ConfirmationPanel>("RemoveConfirmation")!.IsOpen,
                "Removing a failed draft requests confirmation");
            Click(window, view.GetVisualDescendants().OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.Content as string == UiText.KeepFile));
            Check(uploadPage.Batch.Drafts.Contains(draft), "Cancel preserves the failed draft");

            Click(window, RemoveButton());
            Click(window, view.GetVisualDescendants().OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.Content as string == UiText.RemoveFile));
            Check(!uploadPage.Batch.Drafts.Contains(draft), "Confirm removes the failed draft locally");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void Click(Window window, Control control)
        {
            control.BringIntoView();
            VisualHarness.Pump(window);
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                window)!.Value;
            window.MouseMove(point, RawInputModifiers.None);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);

            VisualHarness.Pump(window);
        }

        static void Wait(Window window, Func<bool> condition, string message)
        {
            var started = Environment.TickCount64;
            while (!condition() && Environment.TickCount64 - started < 5000)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(5);
            }

            Check(condition(), message);
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
