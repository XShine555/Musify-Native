using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Core.Tests.Navigation
{
    public sealed class NavigationServiceTests
    {
        public static TheoryData<NativeRoute> Editors => new TheoryData<NativeRoute>()
        {
            NativeRoute.PlaylistEditor,
            NativeRoute.TrackEditor,
            NativeRoute.AlbumEditor
        };

        [Fact(DisplayName = "An empty navigation history cannot go back")]
        public void EmptyHistoryCannotGoBack()
        {
            var navigation = new NavigationService();

            Assert.True(navigation.PreviousRoute == null && !navigation.GoBack());
        }

        [Fact(DisplayName = "Repeating a collection route emits a refresh request without adding history")]
        public void RepeatingCollectionRouteRefreshesWithoutHistory()
        {
            var navigation = new NavigationService();
            var requests = new List<NativeRoute>();
            navigation.NavigationRequested += requests.Add;

            navigation.Navigate(NativeRoute.Collection, recordHistory: true);
            var previous = navigation.PreviousRoute;
            navigation.Navigate(NativeRoute.Collection, recordHistory: true);

            Assert.True(requests.SequenceEqual([NativeRoute.Collection, NativeRoute.Collection])
                && navigation.CurrentRoute == NativeRoute.Collection
                && navigation.PreviousRoute == previous);
        }

        [Fact(DisplayName = "Repeating a profile route emits a refresh request without adding history")]
        public void RepeatingProfileRouteRefreshesWithoutHistory()
        {
            var navigation = new NavigationService();
            var requests = new List<NativeRoute>();
            navigation.NavigationRequested += requests.Add;

            navigation.Navigate(NativeRoute.UserProfile, recordHistory: true);
            var previous = navigation.PreviousRoute;
            var requestCount = requests.Count;
            navigation.Navigate(NativeRoute.UserProfile, recordHistory: true);

            Assert.True(requests.Count == requestCount + 1
                && requests[^1] == NativeRoute.UserProfile
                && navigation.CurrentRoute == NativeRoute.UserProfile
                && navigation.PreviousRoute == previous);
        }

        [Fact(DisplayName = "The account route emits an intent without changing the current route or history")]
        public void AccountRouteEmitsIntentWithoutChangingRoute()
        {
            var navigation = new NavigationService();
            var requests = new List<NativeRoute>();
            navigation.NavigationRequested += requests.Add;
            navigation.Navigate(NativeRoute.Music, recordHistory: true);
            var previous = navigation.PreviousRoute;

            Assert.True(navigation.Navigate(NativeRoute.Account, recordHistory: true)
                && requests[^1] == NativeRoute.Account
                && navigation.CurrentRoute == NativeRoute.Music
                && navigation.PreviousRoute == previous);
        }

        [Theory(DisplayName = "The compact queue remembers its underlying music route")]
        [MemberData(nameof(Editors))]
        public void CompactQueueRemembersMusicRoute(NativeRoute editor)
        {
            var navigation = new NavigationService();
            navigation.Navigate(NativeRoute.Music, recordHistory: true);

            navigation.Navigate(NativeRoute.Queue, recordHistory: true);

            Assert.True(navigation.PreviousRoute == NativeRoute.Music, $"Queue before {editor} must remember Music.");
        }

        [Theory(DisplayName = "An editor route leaves the compact queue's base history intact")]
        [MemberData(nameof(Editors))]
        public void EditorRouteLeavesQueueBaseHistoryIntact(NativeRoute editor)
        {
            var navigation = new NavigationService();
            navigation.Navigate(NativeRoute.Music, recordHistory: true);
            navigation.Navigate(NativeRoute.Queue, recordHistory: true);

            navigation.Navigate(editor, recordHistory: true);

            Assert.True(navigation.CurrentRoute == editor && navigation.PreviousRoute == NativeRoute.Music,
                $"The {editor} route leaves the compact queue's base history intact");
        }

        [Theory(DisplayName = "Closing the compact queue after an editor returns to its base route")]
        [MemberData(nameof(Editors))]
        public void ClosingQueueAfterEditorReturnsToBaseRoute(NativeRoute editor)
        {
            var navigation = new NavigationService();
            navigation.Navigate(NativeRoute.Music, recordHistory: true);
            navigation.Navigate(NativeRoute.Queue, recordHistory: true);
            navigation.Navigate(editor, recordHistory: true);

            // Editor dismissal is an explicit route request; return to the queue before testing its back action.
            navigation.Navigate(NativeRoute.Queue, recordHistory: false);

            Assert.True(navigation.GoBack() && navigation.CurrentRoute == NativeRoute.Music,
                $"Closing the compact queue after {editor} returns to its base route");
        }

        [Fact(DisplayName = "A rejecting navigation guard blocks routes and back without consuming history or emitting events")]
        public void RejectingGuardPreservesHistory()
        {
            var navigation = new NavigationService();
            var requests = new List<NativeRoute>();
            navigation.NavigationRequested += requests.Add;
            navigation.Navigate(NativeRoute.Music, recordHistory: true);
            navigation.Navigate(NativeRoute.Queue, recordHistory: true);
            var current = navigation.CurrentRoute;
            var previous = navigation.PreviousRoute;
            var requestCount = requests.Count;

            navigation.SetGuard(_ => false);

            Assert.True(!navigation.Navigate(NativeRoute.Library, recordHistory: true)
                && !navigation.GoBack()
                && navigation.CurrentRoute == current
                && navigation.PreviousRoute == previous
                && requests.Count == requestCount);
        }

        [Fact(DisplayName = "Clearing the guard restores navigation and preserves the blocked back destination")]
        public void ClearingGuardRestoresNavigation()
        {
            var navigation = new NavigationService();
            navigation.Navigate(NativeRoute.Music, recordHistory: true);
            navigation.Navigate(NativeRoute.Queue, recordHistory: true);
            navigation.SetGuard(_ => false);
            navigation.SetGuard(null);

            Assert.True(navigation.Navigate(NativeRoute.Library, recordHistory: true)
                && navigation.CurrentRoute == NativeRoute.Library
                && navigation.GoBack()
                && navigation.CurrentRoute == NativeRoute.Music);
        }
    }
}
