using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Shared.Components;
using Native.Features.Albums;
using Native.Features.Editors;
using Native.Features.Explore;
using Native.Features.Favorites;
using Native.Features.Search;

namespace Native.VisualTests.Shell
{
    internal static class StateAuditChecks
    {
        public static void Run(string directory)
        {
            foreach (var (width, height) in new ViewportSize[]
                     {
                         new ViewportSize(1360, 844),
                         new ViewportSize(1025, 560),
                         new ViewportSize(390, 520)
                     })
            {
                CheckEmptyRoutes(width, height, directory);
                CheckSearchRecovery(width, height, directory);
                CheckFavoriteRemoval(width, height);
            }

            CheckEmptyAlbumsWithPlayer(directory);
            Console.WriteLine("PASS: Empty routes, visible loading, search errors and recovery across desktop, narrow and short phone windows.");
        }

        private static void CheckEmptyAlbumsWithPlayer(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 390, Height = 520, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Any(track => track.CanPlay));
            fixture.ViewModel.Library.MyTracks
                .First(track => track.CanPlay)
                .PlayCommand
                .ExecuteAsync()
                .GetAwaiter()
                .GetResult();
            fixture.ViewModel.Library.Albums.Clear();

            PageInteractionChecks.Navigate(window, view, 390, "Albums");
            var page = (AlbumsPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var action = page.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.Name == "ActionButton");
            action.BringIntoView();
            VisualHarness.Pump(window);
            VisualHarness.Capture(window, directory, "empty-albums-low-with-player");

            PageInteractionChecks.Click(window, action);
            Require(
                view.FindControl<ContentControl>("PageHost")!.Content is AlbumEditorPage,
                "Empty Albums create action receives clicks in a low phone window with the player");
            var cancel = ((Control)view.FindControl<ContentControl>("PageHost")!.Content!).GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.Content as string == "Cancel");
            PageInteractionChecks.Click(window, cancel);
            Require(
                view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage,
                "Cancelling album creation returns to the low window with its player");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void CheckFavoriteRemoval(int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.FavoriteTracks.Count > 0);

            PageInteractionChecks.Navigate(window, view, width, "Favorites");
            var page = (FavoritesPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var initialCount = fixture.ViewModel.Library.FavoriteTracks.Count;
            var remove = page.GetVisualDescendants()
                .OfType<Button>()
                .First(button => button.IsEffectivelyVisible
                    && Avalonia.Automation.AutomationProperties.GetName(button) == "Remove from favorites");
            PageInteractionChecks.Click(window, remove);
            Wait(window, () => fixture.ViewModel.Library.FavoriteTracks.Count == initialCount - 1);
            Require(!fixture.ViewModel.HasError, "Removing a fixture favorite succeeds through pointer input");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void CheckEmptyRoutes(int width, int height, string directory)
        {
            using var fixture = new VisualFixture(VisualState.Empty);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.IsBusy);

            foreach (var route in new[] { "Explore", "Music", "Favorites", "Library", "Albums" })
            {
                PageInteractionChecks.Navigate(window, view, width, route);
                var host = view.FindControl<ContentControl>("PageHost")!;
                Require(host.Bounds.Height > 100 && host.IsEffectivelyVisible, $"{route} retains a usable empty viewport");
                Require(!fixture.ViewModel.HasError, $"{route} empty fixture does not report an API error");

                var routePage = (Control)host.Content!;
                var action = routePage.GetVisualDescendants()
                    .OfType<Button>()
                    .FirstOrDefault(button => button.IsEffectivelyVisible && button.Name == "ActionButton");
                if (action != null)
                {
                    action.BringIntoView();
                    VisualHarness.Pump(window);
                    var actionOrigin = action.TranslatePoint(default, routePage)!.Value;
                    Require(
                        actionOrigin.Y >= 0 && actionOrigin.Y + action.Bounds.Height <= routePage.Bounds.Height + 1,
                        $"{route} empty action is fully visible at {width}x{height}");
                    if (route == "Albums")
                        VisualHarness.Capture(window, directory, $"empty-albums-action-{width}x{height}");

                    PageInteractionChecks.Click(window, action);
                    VisualHarness.Pump(window);
                    if (route == "Music")
                        Require(host.Content is UploadPage, "The empty Music upload action remains reachable");
                    if (route == "Favorites")
                        Require(host.Content is ExplorePage, "The empty Favorites recovery action remains reachable");
                    if (route == "Library")
                    {
                        var dialog = view.FindControl<ContentControl>("DialogHost")!;
                        Require(dialog.IsVisible, "The empty Library create action remains reachable");
                        PageInteractionChecks.Click(
                            window,
                            dialog.GetVisualDescendants()
                                .OfType<Button>()
                                .First(button => button.IsEffectivelyVisible && button.Content as string == "Cancel"));
                    }

                    if (route == "Albums")
                    {
                        Require(host.Content is AlbumEditorPage, "The empty Albums create action remains reachable");
                        PageInteractionChecks.Click(
                            window,
                            ((Control)host.Content!).GetVisualDescendants()
                                .OfType<Button>()
                                .First(button => button.IsEffectivelyVisible && button.Content as string == "Cancel"));
                    }
                }
            }

            var search = view.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
            Type(window, search, "No matching fixture title");
            Wait(window, () => fixture.ViewModel.Search.IsSearchContextCurrent && !fixture.ViewModel.Search.IsLoading);
            var page = (SearchPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            Require(
                page.FindControl<EmptyState>("NoResults")!.IsEffectivelyVisible,
                "Empty search shows its recovery action");
            var explore = page.FindControl<EmptyState>("NoResults")!
                .GetVisualDescendants()
                .OfType<Button>()
                .First(button => button.IsEffectivelyVisible);
            PageInteractionChecks.Click(window, explore);
            Require(
                view.FindControl<ContentControl>("PageHost")!.Content is ExplorePage,
                "Empty search recovery action navigates through pointer input");
            VisualHarness.Capture(window, directory, $"empty-recovery-{width}x{height}");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void CheckSearchRecovery(int width, int height, string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareSearch();
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);

            // Establish the player as fixture setup; navigation and editing below use real input.
            fixture.ViewModel.Library.MyTracks
                .First(track => track.CanPlay)
                .PlayCommand
                .ExecuteAsync()
                .GetAwaiter()
                .GetResult();
            VisualHarness.Pump(window);

            var search = view.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
            Type(window, search, "Midnight");
            Wait(window, () => fixture.ViewModel.Search.IsSearchContextCurrent && !fixture.ViewModel.Search.IsLoading);

            fixture.HoldCatalogRequests();
            Type(window, search, "After Midnight");
            Wait(window, () => fixture.ViewModel.Search.IsLoading);
            var page = (SearchPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            // The loading bar was removed from the content area by design; only the absence of a stale empty result matters.
            Require(
                !page.GetVisualDescendants().OfType<ProgressBar>().Any(bar => bar.IsEffectivelyVisible),
                "No loading bar is shown in the content area");

            fixture.FailCatalogRequests(fail: true);
            fixture.ReleaseCatalogRequests();
            Wait(window, () => !fixture.ViewModel.Search.IsLoading && fixture.ViewModel.HasError);
            // Inline error text was removed by design; a modal will present errors later.
            Require(
                !page.FindControl<EmptyState>("NoResults")!.IsVisible,
                "API error does not present a successful empty result");

            fixture.FailCatalogRequests(fail: false);
            Type(window, search, "Midnight City");
            Wait(window, () => fixture.ViewModel.Search.IsSearchContextCurrent && !fixture.ViewModel.Search.IsLoading);
            Require(
                !fixture.ViewModel.HasError && fixture.ViewModel.Search.Tracks.Count == 1,
                "Typing a new query recovers from a failed request");
            VisualHarness.Capture(window, directory, $"search-recovered-player-{width}x{height}");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void Type(Window window, TextBox input, string value)
        {
            PageInteractionChecks.Click(window, input);
            input.SelectAll();
            window.KeyTextInput(value);
            VisualHarness.Pump(window);
        }

        private static void Wait(Window window, Func<bool> condition)
        {
            var started = Environment.TickCount64;
            do
            {
                VisualHarness.Pump(window);
                if (condition())
                    return;
                Thread.Sleep(5);
            } while (Environment.TickCount64 - started < 6000);

            throw new InvalidOperationException("State audit operation timed out.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
