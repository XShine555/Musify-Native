using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Pages.Home;
using Musify.Native.Pages.Profile;
using Musify.Native.Pages.Search;
using Musify.Native.Shared.Components.Navigation;

namespace Musify.Native.VisualTests.Pages.Library
{
    static class CatalogAuditChecks
    {
        public static void Run(string directory)
        {
            foreach (var width in new[] { 1360, 1025, 390 })
            {
                using var fixture = new VisualFixture(VisualState.Filled);
                var view = new MainView(fixture.Composition);
                var window = new Window { Width = width, Height = 700, Content = view };
                window.Show();
                Wait(window, () => !fixture.ViewModel.Shell.IsLoading);

                Control navigation = width > 1024
                    ? view.FindControl<SideBar>("DesktopNavigation")!
                    : view.FindControl<BottomNavigation>("NavigationBar")!;
                var homeButton = navigation.GetVisualDescendants().OfType<Button>()
                    .First(button => (button.Tag as Musify.Native.Core.Services.Navigation.NativeRoute?)
                        == Musify.Native.Core.Services.Navigation.NativeRoute.Home);
                Check(homeButton.Cursor?.ToString() == "Hand", "Enabled navigation uses the hand cursor");

                fixture.PrepareSearch();
                var search = view.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
                Click(window, search);
                search.SelectAll();
                window.KeyTextInput("Midnight");
                VisualHarness.Pump(window);
                Wait(window, () => fixture.ViewModel.Search.Query == "Midnight"
                                  && fixture.ViewModel.Search.IsSearchContextCurrent
                                  && !fixture.ViewModel.Shell.IsLoading);

                var page = (SearchPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                Check(!page.FindControl<Button>("AlbumsCategory")!.IsEnabled,
                    "Album filters remain visible but disabled like the WebApp");
                var songs = page.FindControl<Button>("SongsCategory")!;
                Click(window, songs);
                Check(page.FindControl<ScrollViewer>("ResultsScroll")!.Extent.Height
                      > page.FindControl<ScrollViewer>("ResultsScroll")!.Viewport.Height,
                    "Long song results extend beyond the visible viewport");

                var results = page.FindControl<ScrollViewer>("ResultsScroll")!;
                var originalOffset = results.Offset.Y;
                window.MouseWheel(
                    new Point(window.Bounds.Width / 2, window.Bounds.Height / 2),
                    new Vector(0, -480),
                    RawInputModifiers.None);
                VisualHarness.Pump(window);
                Check(results.Offset.Y > originalOffset, "Pointer wheel scrolls through long search results");
                for (var attempt = 0;
                     attempt < 20 && results.Offset.Y < results.Extent.Height - results.Viewport.Height - 1;
                     attempt++)
                {
                    window.MouseWheel(
                        new Point(window.Bounds.Width / 2, window.Bounds.Height / 2),
                        new Vector(0, -480),
                        RawInputModifiers.None);
                    VisualHarness.Pump(window);
                }

                Check(results.Offset.Y >= results.Extent.Height - results.Viewport.Height - 1,
                    "The final search results remain reachable by scrolling");

                Click(window, search);
                search.SelectAll();
                window.KeyTextInput("After Midnight");
                VisualHarness.Pump(window);
                Wait(window, () => fixture.ViewModel.Search.Query == "After Midnight"
                                  && fixture.ViewModel.Search.IsSearchContextCurrent
                                  && !fixture.ViewModel.Shell.IsLoading);
                Check(fixture.ViewModel.Search.Tracks.Single().Title == "After Midnight",
                    "Typing a replacement query refreshes results");

                page = (SearchPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                Click(window, page.FindControl<Button>("UsersCategory")!);
                Wait(window, () => fixture.ViewModel.Search.Users.Count > 0);
                var userCard = page.FindControl<ItemsControl>("UserResults")!.GetVisualDescendants().OfType<Button>()
                    .First(button => button.Classes.Contains("search-user"));
                var selectedUser = (Musify.Native.Core.Models.Users.UserSummary)userCard.DataContext!;
                Click(window, userCard);
                Wait(window, () => view.FindControl<ContentControl>("PageHost")!.Content is UserProfilePage
                                  && fixture.Profile.ProfileUser?.Id == selectedUser.Id
                                  && !fixture.ViewModel.Shell.IsLoading);
                var profile = (UserProfilePage)view.FindControl<ContentControl>("PageHost")!.Content!;
                Check(profile.DataContext is UserProfilePageViewModel profilePage
                      && profilePage.Profile.ProfileUser?.Id == selectedUser.Id,
                    "Clicking a user result opens that user's profile");

                Click(window, homeButton);
                Wait(window, () => view.FindControl<ContentControl>("PageHost")!.Content is HomePage);
                Check(view.FindControl<ContentControl>("PageHost")!.Content is HomePage,
                    "Home navigation returns from a user profile");

                var disabled = new Button { IsEnabled = false };
                window.Content = new Border { Child = disabled };
                VisualHarness.Pump(window);
                Check(disabled.Cursor?.ToString() == "Arrow", "Disabled buttons use the arrow cursor");

                window.Close();
                view.DisposeAsync().CompleteSynchronously();
            }

            Console.WriteLine(
                "PASS: Search typing and scrolling, user profile navigation, and button cursors.");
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

        static void Wait(Window window, Func<bool> condition)
        {
            var started = Environment.TickCount64;
            while (!condition() && Environment.TickCount64 - started < 5000)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(5);
            }

            Check(condition(), "Catalog operation completes in time");
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
