using Native.Core.Services;

namespace Native.Tests;

internal static class NavigationChecks
{
    public static void Run()
    {
        CheckEmptyHistory();
        CheckSameRouteRefreshRequests();
        CheckAccountIntent();
        CheckQueueHistoryAcrossTransientEditors();
        CheckGuardPreservesHistory();
    }

    private static void CheckEmptyHistory()
    {
        var navigation = new NavigationService();
        Check(navigation.PreviousRoute is null && !navigation.GoBack(), "An empty navigation history cannot go back");
    }

    private static void CheckSameRouteRefreshRequests()
    {
        var navigation = new NavigationService();
        var requests = new List<NativeRoute>();
        navigation.NavigationRequested += requests.Add;

        navigation.Navigate(NativeRoute.Collection);
        var previous = navigation.PreviousRoute;
        navigation.Navigate(NativeRoute.Collection);
        Check(requests.SequenceEqual([NativeRoute.Collection, NativeRoute.Collection]) &&
              navigation.CurrentRoute == NativeRoute.Collection && navigation.PreviousRoute == previous,
            "Repeating a collection route emits a refresh request without adding history");

        navigation.Navigate(NativeRoute.UserProfile);
        previous = navigation.PreviousRoute;
        var requestCount = requests.Count;
        navigation.Navigate(NativeRoute.UserProfile);
        Check(requests.Count == requestCount + 1 && requests[^1] == NativeRoute.UserProfile &&
              navigation.CurrentRoute == NativeRoute.UserProfile && navigation.PreviousRoute == previous,
            "Repeating a profile route emits a refresh request without adding history");
    }

    private static void CheckAccountIntent()
    {
        var navigation = new NavigationService();
        var requests = new List<NativeRoute>();
        navigation.NavigationRequested += requests.Add;
        navigation.Navigate(NativeRoute.Music);
        var previous = navigation.PreviousRoute;

        Check(navigation.Navigate(NativeRoute.Account) && requests[^1] == NativeRoute.Account &&
              navigation.CurrentRoute == NativeRoute.Music && navigation.PreviousRoute == previous,
            "The account route emits an intent without changing the current route or history");
    }

    private static void CheckQueueHistoryAcrossTransientEditors()
    {
        var navigation = new NavigationService();
        navigation.Navigate(NativeRoute.Music);

        foreach (var editor in new[]
                 {
                     NativeRoute.PlaylistEditor,
                     NativeRoute.TrackEditor,
                     NativeRoute.AlbumEditor
                 })
        {
            navigation.Navigate(NativeRoute.Queue);
            Check(navigation.PreviousRoute == NativeRoute.Music, "The compact queue remembers its underlying music route");

            navigation.Navigate(editor);
            Check(navigation.CurrentRoute == editor && navigation.PreviousRoute == NativeRoute.Music,
                $"The {editor} route leaves the compact queue's base history intact");

            // Editor dismissal is an explicit route request; return to the queue before testing its back action.
            navigation.Navigate(NativeRoute.Queue, recordHistory: false);
            Check(navigation.GoBack() && navigation.CurrentRoute == NativeRoute.Music,
                $"Closing the compact queue after {editor} returns to its base route");
        }
    }

    private static void CheckGuardPreservesHistory()
    {
        var navigation = new NavigationService();
        var requests = new List<NativeRoute>();
        navigation.NavigationRequested += requests.Add;
        navigation.Navigate(NativeRoute.Music);
        navigation.Navigate(NativeRoute.Queue);

        var current = navigation.CurrentRoute;
        var previous = navigation.PreviousRoute;
        var requestCount = requests.Count;
        navigation.SetGuard(_ => false);

        Check(!navigation.Navigate(NativeRoute.Library) && !navigation.GoBack() &&
              navigation.CurrentRoute == current && navigation.PreviousRoute == previous && requests.Count == requestCount,
            "A rejecting navigation guard blocks routes and back without consuming history or emitting events");

        navigation.SetGuard(null);
        Check(navigation.Navigate(NativeRoute.Library) && navigation.CurrentRoute == NativeRoute.Library &&
              navigation.GoBack() && navigation.CurrentRoute == NativeRoute.Music,
            "Clearing the guard restores navigation and preserves the blocked back destination");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }
}
