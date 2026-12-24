using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class BackNavigationRestorerTests
    {
        [Fact]
        public async Task GoingBackShowsTheCollectionThatWasOpen()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            var first = library.Playlists[0];
            await library.OpenAsync(first, TestContext.Current.CancellationToken);
            await library.OpenAsync(library.Playlists[1], TestContext.Current.CancellationToken);

            host.Navigation.GoBack();

            Assert.Equal(NativeRoute.Collection, host.Navigation.CurrentRoute);
            Assert.Same(first, library.SelectedCollection);
        }

        [Fact]
        public async Task GoingBackAfterDeletingAPlaylistSkipsIt()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            var deleted = library.Playlists[0];
            await library.OpenAsync(deleted, TestContext.Current.CancellationToken);

            await library.Edits.DeletePlaylistAsync(
                deleted.Playlist!.Id,
                TestContext.Current.CancellationToken);
            host.Navigation.GoBack();

            Assert.Equal(NativeRoute.Home, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task GoingBackShowsTheProfileThatWasOpen()
        {
            await using var host = await CreateHostAsync();
            var profile = host.ViewModel.Profile;
            await profile.LoadUserProfileAsync("101", TestContext.Current.CancellationToken);
            await profile.LoadUserProfileAsync("102", TestContext.Current.CancellationToken);

            host.Navigation.GoBack();

            Assert.Equal(NativeRoute.UserProfile, host.Navigation.CurrentRoute);
            Assert.Equal("101", profile.RequestedUserId);
        }

        [Fact]
        public async Task SigningOutForgetsTheVisitedPages()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            await library.OpenAsync(library.Playlists[0], TestContext.Current.CancellationToken);
            host.Navigation.Navigate(NativeRoute.Search, recordHistory: true);

            await host.ViewModel.Session.SignOutAsync(TestContext.Current.CancellationToken);

            Assert.False(host.Navigation.GoBack());
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var server = new LibraryServer();
            server.OwnedPlaylists.Add(LibrarySeed.Playlist(1, "First", description: null));
            server.OwnedPlaylists.Add(LibrarySeed.Playlist(2, "Second", description: null));
            server.Profiles["101"] = CreateProfile("101");
            server.Profiles["102"] = CreateProfile("102");
            var host = new ViewModelHost(
                server,
                signedIn: true,
                remoteQueue: new LocalOnlyQueue(),
                playBack: null,
                dispatcher: null);
            await host.InitializeAsync();

            return host;
        }

        static UserProfile CreateProfile(string id) => new UserProfile(
            id,
            $"User {id}",
            null,
            null,
            null,
            DateTime.UnixEpoch,
            0,
            0,
            IsFollowing: false,
            CanViewFollowers: false);
    }
}
