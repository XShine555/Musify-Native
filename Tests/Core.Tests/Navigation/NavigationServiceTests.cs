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

        [Fact(DisplayName = "An unknown route is rejected instead of opening a default page")]
        public void UnknownRouteIsRejected()
        {
            var navigation = new NavigationService();
            var requests = new List<NativeRoute>();
            navigation.NavigationRequested += requests.Add;

            Assert.Throws<ArgumentOutOfRangeException>(() => navigation.Navigate(NativeRoute.Unknown, recordHistory: true));

            Assert.Empty(requests);
            Assert.Equal(NativeRoute.Home, navigation.CurrentRoute);
        }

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
            var accountRequestCount = 0;
            navigation.NavigationRequested += requests.Add;
            navigation.AccountRequested += () => accountRequestCount++;
            navigation.Navigate(NativeRoute.Music, recordHistory: true);
            var previous = navigation.PreviousRoute;
            var requestCount = requests.Count;

            Assert.True(navigation.Navigate(NativeRoute.Account, recordHistory: true)
                && accountRequestCount == 1
                && requests.Count == requestCount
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

            navigation.AddGuard(new RejectingGuard());

            Assert.True(!navigation.Navigate(NativeRoute.Library, recordHistory: true)
                && !navigation.GoBack()
                && navigation.CurrentRoute == current
                && navigation.PreviousRoute == previous
                && requests.Count == requestCount);
        }

        [Fact(DisplayName = "Removing the guard restores navigation and preserves the blocked back destination")]
        public void RemovingGuardRestoresNavigation()
        {
            var navigation = new NavigationService();
            navigation.Navigate(NativeRoute.Music, recordHistory: true);
            navigation.Navigate(NativeRoute.Queue, recordHistory: true);
            var guard = new RejectingGuard();
            navigation.AddGuard(guard);
            navigation.RemoveGuard(guard);

            Assert.True(navigation.Navigate(NativeRoute.Library, recordHistory: true)
                && navigation.CurrentRoute == NativeRoute.Library
                && navigation.GoBack()
                && navigation.CurrentRoute == NativeRoute.Music);
        }

        [Fact(DisplayName = "One rejecting guard blocks a route that the other guards allow")]
        public void OneRejectingGuardBlocksRoute()
        {
            var navigation = new NavigationService();
            navigation.AddGuard(new AllowingGuard());
            navigation.AddGuard(new RejectingGuard());

            Assert.False(navigation.Navigate(NativeRoute.Library, recordHistory: true));
        }

        sealed class RejectingGuard : INavigationGuard
        {
            public bool CanNavigate(NativeRoute route) => false;
        }

        sealed class AllowingGuard : INavigationGuard
        {
            public bool CanNavigate(NativeRoute route) => true;
        }
    }
}
