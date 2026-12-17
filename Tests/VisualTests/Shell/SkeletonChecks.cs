using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Shared.Components.Navigation;
using Musify.Native.Shared.Components.Skeletons;

namespace Musify.Native.VisualTests.Shell
{
    // Captures each page while its data is held back, and checks that the skeleton gives way to the content.
    static class SkeletonChecks
    {
        static readonly int[] _widths = [390, 1200];

        internal static void Run(string outputDirectory)
        {
            foreach (var width in _widths)
            {

                CaptureLibraryPages(width, outputDirectory);
                CaptureMusic(width, outputDirectory);
                CaptureCollection(width, outputDirectory);
                CaptureSearch(width, outputDirectory);
                CaptureProfile(width, outputDirectory);
                CaptureAdministration(width, outputDirectory);
            }

            CaptureNotifications(1200, outputDirectory);
        }

        // Home, Library, Favorites, Albums, the album editor and the sidebar all wait for the library.
        static void CaptureLibraryPages(int width, string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.HoldRequests("/api/likes");
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            Settle(window);
            Capture(window, outputDirectory, $"home-{width}");

            VisualHarness.Navigate(view, width, "Library");
            Capture(window, outputDirectory, $"library-{width}");

            VisualHarness.Navigate(view, width, "Favorites");
            Capture(window, outputDirectory, $"favorites-{width}");

            VisualHarness.Navigate(view, width, "Albums");
            Capture(window, outputDirectory, $"albums-{width}");

            fixture.Composition.NavigationService.Navigate(NativeRoute.AlbumEditor, recordHistory: true);
            // The phone editor shows the songs on its second step only.
            if (width < 760)
                fixture.ViewModel.Library.Editor.Album.MobileSubmitCommand.Execute(null);

            Capture(window, outputDirectory, $"album-editor-{width}");

            Release(fixture, window, "album editor");
            VisualHarness.Close(window, view);
        }

        static void CaptureMusic(int width, string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var (view, window) = ShowLoaded(fixture, width);
            fixture.HoldRequests("/api/tracks/users/");
            VisualHarness.Navigate(view, width, "Music");
            Capture(window, outputDirectory, $"music-{width}");

            Release(fixture, window, "music");
            VisualHarness.Close(window, view);
        }

        static void CaptureCollection(int width, string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var (view, window) = ShowLoaded(fixture, width);
            fixture.HoldRequests("/api/playlists/");
            var opened = fixture.ViewModel.Library.Playlists[0].OpenCommand.ExecuteAsync(null);
            Capture(window, outputDirectory, $"collection-{width}");

            Release(fixture, window, "collection");
            opened.CompleteSynchronously();
            VisualHarness.Close(window, view);
        }

        static void CaptureSearch(int width, string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var (view, window) = ShowLoaded(fixture, width);
            fixture.PrepareSearch();
            fixture.HoldRequests("/api/tracks");
            fixture.Composition.NavigationService.Navigate(NativeRoute.Search, recordHistory: true);
            fixture.ViewModel.Search.Query = "midnight";
            var searched = fixture.ViewModel.Search.SearchCommand.ExecuteAsync(null);
            Capture(window, outputDirectory, $"search-{width}");

            var songs = view.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "SongsCategory");
            VisualHarness.Click(songs);
            Capture(window, outputDirectory, $"search-songs-{width}");

            Release(fixture, window, "search");
            searched.CompleteSynchronously();
            VisualHarness.Close(window, view);
        }

        static void CaptureProfile(int width, string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var (view, window) = ShowLoaded(fixture, width);
            fixture.PrepareProfile();
            fixture.HoldRequests("/api/users/");
            var loaded = fixture.Profile.LoadUserProfileAsync(VisualFixture.LayoutUserId, CancellationToken.None);
            Capture(window, outputDirectory, $"profile-{width}");

            Release(fixture, window, "profile");
            loaded.CompleteSynchronously();
            VisualHarness.Close(window, view);
        }

        static void CaptureAdministration(int width, string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled, isAdministrator: true);
            var (view, window) = ShowLoaded(fixture, width);
            fixture.HoldRequests("/api/admin/");

            NativeRoute[] routes =
            [
                NativeRoute.AdminOverview, NativeRoute.AdminSongs, NativeRoute.AdminPlaylists,
                NativeRoute.AdminAlbums, NativeRoute.AdminUsers, NativeRoute.AdminActivity
            ];
            foreach (var route in routes)
            {
                fixture.Composition.NavigationService.Navigate(route, recordHistory: true);
                Capture(window, outputDirectory, $"{route.ToString().ToLowerInvariant()}-{width}");
            }

            Release(fixture, window, "administration");
            VisualHarness.Close(window, view);
        }

        static void CaptureNotifications(int width, string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var (view, window) = ShowLoaded(fixture, width);
            fixture.HoldRequests("/api/notifications");
            var button = view.FindControl<TopBar>("TopBar")!.FindControl<Button>("NotificationButton")!;
            button.Flyout!.ShowAt(button);
            Capture(window, outputDirectory, $"notifications-{width}");

            Release(fixture, window, "notifications");
            VisualHarness.Close(window, view);
        }

        static (MainView View, Window Window) ShowLoaded(VisualFixture fixture, int width)
        {
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);

            return (view, window);
        }

        static void Capture(Window window, string outputDirectory, string name)
        {
            Settle(window);
            var boneCount = CountBones(window);
            Console.WriteLine(boneCount > 0
                ? $"PASS: {name} shows {boneCount} skeleton shapes."
                : $"FAIL: {name} shows no skeleton while its data is held.");
            VisualHarness.Capture(window, outputDirectory, "skeleton-" + name);
        }

        static void Release(VisualFixture fixture, Window window, string name)
        {
            fixture.ReleaseHeldRequests();

            var started = Environment.TickCount64;
            do
                Settle(window);
            while (CountBones(window) > 0 && Environment.TickCount64 - started < 5000);

            var boneCount = CountBones(window);
            Console.WriteLine(boneCount == 0
                ? $"PASS: The {name} skeleton gives way to the content."
                : $"FAIL: {boneCount} skeleton shapes of {name} stay after its data arrives.");
        }

        // Long enough for the shell indicator delay, so a spinner over a skeleton would show in the capture.
        static void Settle(Window window)
        {
            var started = Environment.TickCount64;
            while (Environment.TickCount64 - started < 400)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(8);
            }
        }

        static int CountBones(Window window) =>
            window.GetVisualDescendants().OfType<SkeletonBone>().Count(bone => bone.IsEffectivelyVisible);
    }
}
