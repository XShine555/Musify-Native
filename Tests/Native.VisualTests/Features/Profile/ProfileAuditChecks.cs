using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Core.Models.Tracks;
using Native.Features.Profile;
using Native.Core.ViewModels;

namespace Native.VisualTests.Features.Profile
{
    internal static class ProfileAuditChecks
    {
        public static void Run(string directory)
        {
            foreach (var (width, height) in new ViewportSize[]
                         { new ViewportSize(390, 520), new ViewportSize(1360, 844) })
                CheckSongsFlow(width, height, directory);
            foreach (var (width, height) in new ViewportSize[]
                         { new ViewportSize(390, 520), new ViewportSize(1360, 844) })
                CheckEmptyVisitorFollow(width, height, directory);
            Console.WriteLine("PASS: Profile created songs preview, See all/back pointer flow, and full-list scrolling.");
        }

        private static void CheckEmptyVisitorFollow(int width, int height, string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareVisitorProfile();
            var view = new MainView(fixture.Composition);
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            Pump(window);
            Wait(window, () => !fixture.ViewModel.IsBusy);
            fixture.Profile.LoadUserProfileAsync("profile-visitor", cancellationToken: CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.Profile.ProfileUser != null);

            var page = (UserProfilePage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var followButton = page.FindControl<Button>("FollowButton")!;
            Require(followButton.IsVisible && page.FindControl<Border>("EmptyProfile")!.IsVisible,
                $"Empty visitor profile retains its header follow button at {width}x{height}");
            VisualHarness.Capture(window, directory, $"profile-empty-visitor-{width}");
            Require(page.FindControl<TextBlock>("ProfileCounts")!.Text?.StartsWith("4 followers", StringComparison.Ordinal)
                    == true,
                "Visitor profile starts with four followers");

            if (width > 1024)
            {
                var emptyAction = page.FindControl<Native.Shared.Components.EmptyState>("EmptyStateContent")!
                    .FindControl<Button>("ActionButton")!;
                Require(emptyAction.IsVisible && (string?)emptyAction.Content == "Seguir",
                    "Desktop empty state exposes its localized follow action");
                Click(window, emptyAction);
            }
            else
            {
                Click(window, followButton);
            }

            Wait(window, () => !fixture.ViewModel.IsBusy
                              && page.FindControl<TextBlock>("ProfileCounts")!.Text?.StartsWith("5 followers",
                                  StringComparison.Ordinal) == true);
            Require((string?)followButton.Content == "Unfollow", "Following updates the header action label");

            Click(window, followButton);
            Wait(window, () => !fixture.ViewModel.IsBusy
                              && page.FindControl<TextBlock>("ProfileCounts")!.Text?.StartsWith("4 followers",
                                  StringComparison.Ordinal) == true);
            Require((string?)followButton.Content == "Follow", "Unfollowing restores the header action label");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
        }

        private static void CheckSongsFlow(int width, int height, string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            var view = new MainView(fixture.Composition);
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            Pump(window);
            Wait(window, () => !fixture.ViewModel.IsBusy);
            fixture.Profile.LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.Profile.ProfileUser != null);

            var playableTrack = fixture.ViewModel.Library.MyTracks.FirstOrDefault(track => track.CanPlay)
                ?? throw new InvalidOperationException("Profile audit fixture has no playable player track.");
            playableTrack.PlayCommand.ExecuteAsync().GetAwaiter().GetResult();
            for (var index = 1; index <= 30; index++)
                fixture.Profile.ProfileTracks.Add(CreateTrack($"Audit profile song {index}"));
            Pump(window);

            var page = (UserProfilePage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var scroll = page.FindControl<ScrollViewer>("ProfileScroll")!;
            var seeAll = page.FindControl<Button>("SeeAllSongsButton")!;
            Require(seeAll.IsVisible, $"See all is visible on the profile at {width}x{height}");
            var previewCards = page.FindControl<ItemsControl>("CreatedSongsList")!.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("created-song-card") && button.IsVisible)
                .ToArray();
            Require(previewCards.Length == (width <= 1024 ? 1 : 4),
                $"Profile preview shows {(width <= 1024 ? "one compact song" : "four desktop songs")} at {width}x{height}");

            Click(window, seeAll);
            Pump(window);
            Require(page.FindControl<StackPanel>("AllSongsNavigation")!.IsVisible,
                $"See all opens the full created-songs mode at {width}x{height}");
            Require(page.FindControl<TextBlock>("AllSongsCount")!.Text == "34 songs",
                "Full created-songs view shows the complete song count");
            var songs = page.FindControl<ItemsControl>("CreatedSongsList")!;
            var cards = songs.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("created-song-card")).ToArray();
            Require(cards.Length == 34, "Full created-songs mode displays every profile track");
            VisualHarness.Capture(window, directory, $"profile-all-songs-{width}");

            var firstCover = cards[0].GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("created-song-cover"));
            var firstTitle = cards[0].GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Classes.Contains("created-song-title"));
            Require(cards[0].Bounds.Height == (width <= 1024 ? 56 : 88) &&
                    firstCover.Bounds.Width == (width <= 1024 ? 32 : 64) && firstTitle.FontSize == 16,
                $"Created-song rows match Web dimensions at {width}x{height}");

            var lastSong = cards.Single(button =>
                button.DataContext is TrackViewModel track && track.Title == "Audit profile song 30");
            scroll.ScrollToHome();
            Pump(window);
            var pointer = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            var observedLastSong = false;
            for (var attempt = 0;
                 attempt < 400 && scroll.Offset.Y < scroll.Extent.Height - scroll.Viewport.Height - 1;
                 attempt++)
            {
                window.MouseWheel(pointer, new Vector(0, -1), RawInputModifiers.None);
                Pump(window);
                observedLastSong |= IsInside(scroll, lastSong);
            }

            Require(observedLastSong,
                $"Pointer wheel can bring the final created song fully into view at {width}x{height}");
            Require(scroll.Offset.Y >= scroll.Extent.Height - scroll.Viewport.Height - 1,
                $"Pointer wheel reaches the end of the full created-songs view at {width}x{height}");

            var back = page.FindControl<Button>("BackToProfileButton")!;
            Click(window, back);
            Require(!page.FindControl<StackPanel>("AllSongsNavigation")!.IsVisible && seeAll.IsVisible,
                $"Back to profile restores the profile preview at {width}x{height}");
            VisualHarness.Capture(window, directory, $"profile-preview-{width}");
            if (width <= 1024)
            {
                var visibleCards = songs.GetVisualDescendants().OfType<Button>()
                    .Where(button => button.Classes.Contains("created-song-card") && button.IsVisible)
                    .ToArray();
                Require(visibleCards.Length == 1, "Compact profile preview shows one created song before See all");
                var previewCover = visibleCards[0].GetVisualDescendants().OfType<Border>()
                    .Single(border => border.Classes.Contains("created-song-cover"));
                Require(visibleCards[0].Bounds.Height == 72 && previewCover.Bounds.Width == 48,
                    "Compact profile preview uses the 72px row and 48px cover dimensions");
            }

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
        }

        private static TrackViewModel CreateTrack(string title)
        {
            var now = DateTime.UtcNow;
            var track = new Track(Guid.NewGuid(), title, "Visual Audit", "Completed", 180, 0, now, now,
                "layout-sample", ["Pop"], IsExplicit: false);
            return new TrackViewModel(
                track,
                _ => Task.CompletedTask,
                _ => Task.CompletedTask,
                isLiked: false,
                coverUrl: null,
                queueEntryId: null,
                selectQueueEntry: null,
                canSelectQueueEntry: null);
        }

        private static bool IsInside(ScrollViewer scroll, Control control)
        {
            var origin = control.TranslatePoint(default, scroll)!.Value;
            return origin.X >= 0 && origin.Y >= 0
                   && origin.X + control.Bounds.Width <= scroll.Viewport.Width + 1
                   && origin.Y + control.Bounds.Height <= scroll.Viewport.Height + 1;
        }

        private static void Click(Window window, Control control)
        {
            control.BringIntoView();
            Pump(window);
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                window)!.Value;
            window.MouseMove(point, RawInputModifiers.None);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);

            Pump(window);
        }

        private static void Wait(Window window, Func<bool> ready)
        {
            var started = Environment.TickCount64;
            do
            {
                Pump(window);
                if (ready())
                    return;
                Thread.Sleep(10);
            } while (Environment.TickCount64 - started < 5000);
            throw new TimeoutException("Profile audit fixture did not become ready.");
        }

        private static void Pump(Window window)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
