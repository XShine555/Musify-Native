using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.ViewModels
{
    public sealed class PageLoadingTests
    {
        const string VisitorId = "visitor";

        [Fact]
        public async Task HomeAndLibraryArePendingWhileTheSignedInLibraryLoads()
        {
            await using var host = CreateHost(new LibraryServer(), signedIn: true);
            var response = CreateGate(host, "/api/likes");

            var pending = host.InitializeAsync();
            try
            {
                Assert.True(host.ViewModel.Home.ContentLoad.IsPending);
                Assert.True(host.ViewModel.Home.ShowsHeroContent);
                Assert.False(host.ViewModel.Home.ShowsEmptyState);
                Assert.True(host.ViewModel.Library.ContentLoad.IsPending);
                Assert.False(host.ViewModel.Library.ShowsEmptyPlaylists);
                Assert.False(host.ViewModel.Library.ShowsEmptyFavorites);
            }
            finally
            {
                response.SetResult();
                await pending;
            }

            Assert.False(host.ViewModel.Home.ContentLoad.IsPending);
            Assert.True(host.ViewModel.Home.ShowsEmptyState);
            Assert.False(host.ViewModel.Library.ContentLoad.IsPending);
            Assert.True(host.ViewModel.Library.ShowsEmptyPlaylists);
        }

        [Fact]
        public async Task AnAnonymousHomeStopsLoadingBeforeTheExploreSearchEnds()
        {
            await using var host = CreateHost(new LibraryServer(), signedIn: false);
            var response = CreateGate(host, "/api/tracks");

            var pending = host.InitializeAsync();
            try
            {
                Assert.False(host.ViewModel.Home.ContentLoad.IsPending);
            }
            finally
            {
                response.SetResult();
                await pending;
            }
        }

        [Fact]
        public async Task RefreshingLoadedContentDoesNotShowItAsPending()
        {
            await using var host = CreateHost(new LibraryServer(), signedIn: true);
            await host.InitializeAsync();
            var response = CreateGate(host, "/api/likes");

            var pending = host.InitializeAsync();
            try
            {
                Assert.False(host.ViewModel.Library.ContentLoad.IsPending);
            }
            finally
            {
                response.SetResult();
                await pending;
            }
        }

        [Fact]
        public async Task AnOpenedCollectionIsPendingWhileItsSongsLoad()
        {
            var server = new LibraryServer();
            var playlist = TestData.Playlist(1, "Focus");
            server.OwnedPlaylists.Add(playlist);
            server.PlaylistTracks[playlist.Id] = [TestData.Track(2, owner: LibraryServer.OwnerId, title: null)];
            await using var host = CreateHost(server, signedIn: true);
            await host.InitializeAsync();
            var collection = Assert.Single(host.ViewModel.Library.Playlists);
            var response = CreateGate(host, $"/api/playlists/{playlist.Id}/tracks");

            var pending = collection.OpenCommand.ExecuteAsync(null);
            var detail = new CollectionDetailViewModel(host.ViewModel.Library, host.ViewModel.Search.Tracks);
            detail.Activate();
            try
            {
                Assert.Equal(NativeRoute.Collection, host.Navigation.CurrentRoute);
                Assert.True(detail.IsPending);
                Assert.False(detail.ShowContent);
                Assert.False(detail.ShowEmptyState);
            }
            finally
            {
                response.SetResult();
                await pending;
            }

            Assert.False(detail.IsPending);
            Assert.True(detail.ShowControls);
            Assert.Single(detail.DisplayedTracks);
            detail.Deactivate();
        }

        [Fact]
        public async Task AProfileOpensBeforeItsDataAndIsPendingMeanwhile()
        {
            var server = new LibraryServer();
            server.Profiles[VisitorId] =
                new UserProfile(VisitorId, "Visitor", null, null, null, DateTime.UnixEpoch, 1, 2, false, true);
            await using var host = CreateHost(server, signedIn: true);
            await host.InitializeAsync();
            var page = new UserProfilePageViewModel(host.ViewModel.Profile);
            page.Activate();
            var response = CreateGate(host, $"/api/users/{VisitorId}/profile");

            var pending = host.ViewModel.Profile.LoadUserProfileAsync(VisitorId, TestContext.Current.CancellationToken);
            try
            {
                Assert.Equal(NativeRoute.UserProfile, host.Navigation.CurrentRoute);
                Assert.True(page.IsPending);
                Assert.False(page.ProfileHeaderVisible);
            }
            finally
            {
                response.SetResult();
                await pending;
            }

            Assert.False(page.IsPending);
            Assert.True(page.ProfileHeaderVisible);
            page.Deactivate();
        }

        [Fact]
        public async Task AFailedProfileDoesNotLeaveThePreviousOneOnScreen()
        {
            var server = new LibraryServer();
            server.Profiles[VisitorId] =
                new UserProfile(VisitorId, "Visitor", null, null, null, DateTime.UnixEpoch, 1, 2, false, true);
            await using var host = CreateHost(server, signedIn: true);
            await host.InitializeAsync();
            await host.ViewModel.Profile.LoadUserProfileAsync(VisitorId, TestContext.Current.CancellationToken);

            await host.ViewModel.Profile.LoadUserProfileAsync("missing", TestContext.Current.CancellationToken);

            Assert.Null(host.ViewModel.Profile.ProfileUser);
            Assert.True(host.ViewModel.Shell.HasError);
        }

        static ViewModelHost CreateHost(LibraryServer server, bool signedIn) =>
            new ViewModelHost(server, signedIn, new LocalOnlyQueue(), playBack: null, dispatcher: null);

        static TaskCompletionSource CreateGate(ViewModelHost host, string path)
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Server.PathGates[path] = gate.Task;

            return gate;
        }
    }
}
