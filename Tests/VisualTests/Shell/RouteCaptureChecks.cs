using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Components;

namespace Musify.Native.VisualTests.Shell
{
    static class RouteCaptureChecks
    {
        internal static void CaptureState(int width, VisualState state, string outputDirectory)
        {
            using var fixture = new VisualFixture(state);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Capture(window, outputDirectory, $"native-{state.ToString().ToLowerInvariant()}-{width}");
            VisualHarness.Close(window, view);
        }

        internal static void CaptureFilledRoutes(int width, string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            StartReferencePlayback(fixture.ViewModel);
            VisualHarness.Capture(window, outputDirectory, $"native-home-{width}");

            VisualHarness.Navigate(view, width, "Explore");
            VisualHarness.Capture(window, outputDirectory, $"native-explore-{width}");
            VisualHarness.Navigate(view, width, "Library");
            VisualHarness.Capture(window, outputDirectory, $"native-library-{width}");

            fixture.ViewModel.Library.Playlists[0].OpenCommand.ExecuteAsync().CompleteSynchronously();
            var collectionHost = view.FindControl<ContentControl>("PageHost")!;
            if (collectionHost.Content is not Musify.Native.Features.Collections.CollectionDetailPage ||
                !view.FindControl<Border>("Workspace")!.IsVisible || !view.FindControl<TopBar>("TopBar")!.IsVisible)
            {
                throw new InvalidOperationException(
                    $"Collection route did not render. Route={fixture.Composition.NavigationService.CurrentRoute}, Page={collectionHost.Content?.GetType().Name}, Workspace={view.FindControl<Border>("Workspace")!.IsVisible}, TopBar={view.FindControl<TopBar>("TopBar")!.IsVisible}.");
            }

            VisualHarness.Capture(window, outputDirectory, $"native-collection-{width}");
            if (width <= 1024)
                VerifyListViewport(view, "CollectionScroll", 0);

            fixture.ViewModel.Library.Editor.CreatePlaylistCommand.Execute(null);
            if (view.FindControl<ContentControl>("DialogHost")!.Content is not Musify.Native.Features.Editors.PlaylistEditorPage)
                throw new InvalidOperationException("PlaylistEditor route did not attach its dialog page.");
            VisualHarness.Capture(window, outputDirectory, $"native-playlist-editor-{width}");
            fixture.ViewModel.Library.Editor.CancelEditorCommand.Execute(null);
            if (view.FindControl<ContentControl>("DialogHost")!.IsVisible)
                throw new InvalidOperationException("The playlist dialog did not close.");

            VisualHarness.Navigate(view, width, "Favorites");
            VisualHarness.Capture(window, outputDirectory, $"native-favorites-{width}");
            if (width <= 1024)
            {
                VerifyListViewport(view, "MobileTracksScroll", 24);
                var favorites = (Musify.Native.Features.Favorites.FavoritesPage)view.FindControl<ContentControl>("PageHost")!
                    .Content!;
                var tracks = fixture.ViewModel.Favorites.DisplayedTracks.ToArray();
                while (fixture.ViewModel.Favorites.DisplayedTracks.Count > 1)
                    fixture.ViewModel.Favorites.DisplayedTracks.RemoveAt(1);
                window.UpdateLayout();
                VerifyListViewport(view, "MobileTracksScroll", 24);

                foreach (var track in tracks.Skip(1))
                    fixture.ViewModel.Favorites.DisplayedTracks.Add(track);
                window.UpdateLayout();
                var scroll = favorites.FindControl<ScrollViewer>("MobileTracksScroll")!;
                scroll.ScrollToEnd();
                Dispatcher.UIThread.RunJobs();
                if (scroll.Extent.Height > scroll.Viewport.Height && scroll.Offset.Y <= 0)
                    throw new InvalidOperationException("The last favorite cannot be reached by scrolling.");
                scroll.ScrollToHome();
            }

            VisualHarness.Navigate(view, width, "Music");
            VisualHarness.Capture(window, outputDirectory, $"native-music-{width}");
            fixture.ViewModel.Library.Editor.EditTrackCommand.Execute(fixture.ViewModel.Library.MyTracks[0]);
            VisualHarness.Capture(window, outputDirectory, $"native-track-editor-{width}");
            if (width == 390)
            {
                var editor = (Musify.Native.Features.Editors.TrackEditorPage)view.FindControl<ContentControl>("TrackEditorHost")!
                    .Content!;
                editor.FindControl<TextBox>("MobileTitleInput")!.Text = "Unsaved mobile title";
                editor.SetResponsiveMode(isCompact: false);
                if (editor.FindControl<TextBox>("DesktopTitleInput")!.Text != "Unsaved mobile title")
                    throw new InvalidOperationException("Changing editor layout lost the unsaved title.");
                editor.FindControl<TextBox>("DesktopTitleInput")!.Text = "Unsaved desktop title";
                editor.SetResponsiveMode(isCompact: true);
                if (editor.FindControl<TextBox>("MobileTitleInput")!.Text != "Unsaved desktop title")
                    throw new InvalidOperationException("Returning to the compact editor lost the unsaved title.");
            }

            fixture.ViewModel.Library.Editor.CancelEditorCommand.Execute(null);
            fixture.ViewModel.Library.Editor.UploadCommand.Execute(null);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Capture(window, outputDirectory, $"native-upload-{width}");
            var uploadPage = (Musify.Native.Features.Editors.UploadPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            foreach (var title in new[] { "Midnight City", "Space Song", "Sunset Lover" })
            {
                var draft = uploadPage.Batch!.Add(new Musify.Native.Core.Models.Uploads.UploadAsset(
                    title + ".mp3",
                    "mp3",
                    "audio/mpeg",
                    3,
                    () => Task.FromResult<Stream>(new MemoryStream([1, 2, 3]))));
            }

            VisualHarness.Capture(window, outputDirectory, $"native-upload-review-{width}");
            if (width <= 1024)
                VerifyListViewport(view, "ReviewScroll", 80);
            var editFile = uploadPage.GetVisualDescendants()
                .OfType<Button>()
                .First(button => button.Tag is UploadDraftViewModel
                    && button.IsEffectivelyVisible
                    && (width <= 1024
                        ? button.Classes.Contains("draft-mobile-main")
                        : button.Classes.Contains("icon-button")));
            editFile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            VisualHarness.Capture(window, outputDirectory, $"native-upload-editor-{width}");
            uploadPage.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Content as string == "Save changes")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (uploadPage.IsEditorOpen)
                throw new InvalidOperationException("The upload editor did not close.");

            VisualHarness.Navigate(view, width, "Albums");
            VisualHarness.Capture(window, outputDirectory, $"native-albums-{width}");
            if (width <= 1024)
                VerifyListViewport(view, "AlbumScroll", 24);
            fixture.ViewModel.Library.Editor.CreateAlbumCommand.Execute(null);
            VisualHarness.Capture(window, outputDirectory, $"native-album-editor-{width}");

            fixture.PrepareSearch();
            VisualHarness.Navigate(view, width, "Home");
            var searchInput = view.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
            searchInput.Text = "midnight";
            searchInput.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            var searchStarted = Environment.TickCount64;
            while (view.GetVisualDescendants().OfType<Musify.Native.Features.Search.SearchPage>().FirstOrDefault() == null
                && Environment.TickCount64 - searchStarted < 5000)
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(5);
            }

            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Capture(window, outputDirectory, $"native-search-{width}");
            var songsFilter = view.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Tag as string == "songs" && button.Name == "SongsCategory");
            songsFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            VisualHarness.Capture(window, outputDirectory, $"native-search-songs-{width}");

            fixture.PrepareProfile();
            fixture.ViewModel.SearchText = "";
            fixture.Profile
                .LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None)
                .CompleteSynchronously();
            VisualHarness.Capture(window, outputDirectory, $"native-profile-{width}");

            Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
            fixture.ViewModel.SearchText = "";
            VisualHarness.Navigate(view, width, "Home");
            VisualHarness.Capture(window, outputDirectory, $"native-home-light-{width}");
            if (width > 1024)
                VerifyPlayerInteraction(window, fixture.ViewModel);

            VisualHarness.Close(window, view);
        }

        static void VerifyPlayerInteraction(Window window, MusifyViewModel viewModel)
        {
            var slider = window.GetVisualDescendants().OfType<Slider>().Single(control => control.Name == "ProgressSlider");
            var point = slider.TranslatePoint(
                new Point(slider.Bounds.Width * 0.75, slider.Bounds.Height / 2),
                window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            if (viewModel.Player.PositionSeconds < 110 || viewModel.Player.PositionSeconds > 140)
                throw new InvalidOperationException("Clicking the playback range did not seek the media engine.");

            var volume = window.GetVisualDescendants().OfType<Slider>().Single(control => control.Name == "VolumeSlider");
            point = volume.TranslatePoint(new Point(volume.Bounds.Width * 0.25, volume.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            if (viewModel.Player.Volume < 0.15 || viewModel.Player.Volume > 0.35)
                throw new InvalidOperationException("Clicking the volume range did not set the requested level.");
            Console.WriteLine("PASS: Player ranges seek and change volume through headless pointer input.");
        }

        static void VerifyListViewport(MainView view, string name, double bottomInset)
        {
            var page = (UserControl)view.FindControl<ContentControl>("PageHost")!.Content!;
            var scroll = page.FindControl<ScrollViewer>(name)!;
            if (name == "AlbumScroll" && !scroll.IsEffectivelyVisible)
            {
                var emptyArea = page.FindControl<Border>("EmptyArea")!;
                var emptyBottom = emptyArea.TranslatePoint(new Point(0, emptyArea.Bounds.Height), page)!.Value.Y;
                if (!emptyArea.IsEffectivelyVisible || Math.Abs(emptyBottom - (page.Bounds.Height - bottomInset)) > 1)
                    throw new InvalidOperationException($"Empty album state does not fill the available area: bottom={emptyBottom}, page={page.Bounds.Height}.");
                return;
            }

            var bottom = scroll.TranslatePoint(new Point(0, scroll.Bounds.Height), page)!.Value.Y;
            if (scroll.Viewport.Height <= 0 || Math.Abs(bottom - (page.Bounds.Height - bottomInset)) > 1)
                throw new InvalidOperationException($"{name} does not fill the available list area: bottom={bottom}, page={page.Bounds.Height}.");
        }

        static void StartReferencePlayback(MusifyViewModel viewModel)
        {
            var referenceTrack = viewModel.Library.MyTracks.FirstOrDefault(track => track.Title == "Raging Wolf")
                ?? throw new InvalidOperationException("The filled fixture is missing its initial player track.");
            var playTask = referenceTrack.PlayCommand.ExecuteAsync();
            var started = Environment.TickCount64;
            while (!playTask.IsCompleted && Environment.TickCount64 - started < 5000)
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(5);
            }

            playTask.CompleteSynchronously();
            viewModel.Library.MyTracks.Remove(referenceTrack);
            viewModel.Player.Volume = 0.67;
            viewModel.Player.Seek(19);
            Dispatcher.UIThread.RunJobs();
        }
    }
}
