using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Profile
{
    public sealed class UserProfilePageViewModelTests
    {
        const string VisitorId = "visitor";

        [Fact]
        public async Task ActivePageDescribesAPopulatedVisitorProfile()
        {
            await using var host = await LoadProfileAsync(VisitorId, populated: true);
            var page = new UserProfilePageViewModel(host.ViewModel.Profile);

            page.Activate();

            Assert.True(page.ProfileHeaderVisible);
            Assert.False(page.EmptyProfileVisible);
            Assert.True(page.PlaylistsSectionVisible);
            Assert.True(page.AlbumsSectionVisible);
            Assert.True(page.CreatedSongsSectionVisible);
            Assert.True(page.CreatedSongsHeadingVisible);
            Assert.True(page.SeeAllSongsVisible);
            Assert.False(page.AllSongsNavigationVisible);
            Assert.Equal("1 song", page.AllSongsCountText);
            Assert.Equal("1,234 followers · 2 following", page.ProfileCountsText);
            Assert.Equal("1,234 followers", page.FollowersText);
            Assert.Equal("2 following", page.FollowingText);
            Assert.Equal("Follow", page.FollowButtonText);
            Assert.Equal("Seguir", page.EmptyActionLabel);
            Assert.True(page.FollowButtonVisible);
            Assert.Equal("VN", page.InitialsText);
        }

        [Fact]
        public async Task AllSongsModeReplacesTheOverviewWithTheSongList()
        {
            await using var host = await LoadProfileAsync(VisitorId, populated: true);
            var page = new UserProfilePageViewModel(host.ViewModel.Profile);
            page.Activate();

            page.ShowAllSongs = true;

            Assert.False(page.ProfileHeaderVisible);
            Assert.False(page.PlaylistsSectionVisible);
            Assert.False(page.AlbumsSectionVisible);
            Assert.True(page.CreatedSongsSectionVisible);
            Assert.False(page.CreatedSongsHeadingVisible);
            Assert.False(page.SeeAllSongsVisible);
            Assert.True(page.AllSongsNavigationVisible);
        }

        [Fact]
        public async Task VisitorWithNothingPublishedSeesTheEmptyProfileState()
        {
            await using var host = await LoadProfileAsync("quiet", populated: false);
            var page = new UserProfilePageViewModel(host.ViewModel.Profile);

            page.Activate();

            Assert.True(page.EmptyProfileVisible);
            Assert.False(page.PlaylistsSectionVisible);
            Assert.False(page.AlbumsSectionVisible);
            Assert.False(page.CreatedSongsSectionVisible);
            Assert.Equal("0 songs", page.AllSongsCountText);
        }

        [Fact]
        public async Task OwnProfileHasNoFollowButtonAndNeverShowsTheEmptyState()
        {
            await using var host = await LoadProfileAsync(LibraryServer.OwnerId, populated: false);
            var page = new UserProfilePageViewModel(host.ViewModel.Profile);

            page.Activate();

            Assert.False(page.FollowButtonVisible);
            Assert.False(page.EmptyProfileVisible);
            Assert.True(page.CreatedSongsSectionVisible);
        }

        [Fact]
        public async Task FollowingUpdatesTheButtonTextAndTheEmptyStateLabel()
        {
            await using var host = await LoadProfileAsync(VisitorId, populated: true);
            var page = new UserProfilePageViewModel(host.ViewModel.Profile);
            page.Activate();

            await host.ViewModel.Profile.ToggleFollowCommand.ExecuteAsync(null);

            Assert.Equal("Unfollow", page.FollowButtonText);
            Assert.Equal("Dejar de seguir", page.EmptyActionLabel);
            Assert.Equal("1,235 followers · 2 following", page.ProfileCountsText);
        }

        [Fact]
        public async Task DeactivatedPageStopsFollowingProfileChanges()
        {
            await using var host = await LoadProfileAsync(VisitorId, populated: true);
            var page = new UserProfilePageViewModel(host.ViewModel.Profile);
            page.Activate();
            page.Deactivate();

            await host.ViewModel.Profile.ToggleFollowCommand.ExecuteAsync(null);

            Assert.Equal("Follow", page.FollowButtonText);
        }

        [Fact]
        public async Task RepeatedActivationRefreshesOnlyOnce()
        {
            await using var host = await LoadProfileAsync(VisitorId, populated: true);
            var page = new UserProfilePageViewModel(host.ViewModel.Profile);
            var presentations = 0;
            page.PresentationChanged += () => presentations++;

            page.Activate();
            page.Activate();
            page.Deactivate();
            page.Deactivate();

            Assert.Equal(1, presentations);
        }

        static async Task<ViewModelHost> LoadProfileAsync(string userId, bool populated)
        {
            var server = new LibraryServer();
            server.Profiles[userId] = populated
                ? new UserProfile(userId, "Visitor Name", null, null, null, DateTime.UnixEpoch, 1234, 2, false, true)
                : new UserProfile(userId, "Quiet Person", null, null, null, DateTime.UnixEpoch, 0, 0, false, true);
            if (populated)
            {
                server.UserTracks[userId] = [TestData.Track(5, owner: userId, title: null)];
                server.UserAlbums[userId] = [TestData.Album(5, owner: userId)];
                server.UserPlaylists[userId] = [TestData.Playlist(5, "Public mix")];
            }

            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playback: null, dispatcher: null);
            await host.InitializeAsync();
            await host.ViewModel.Profile.LoadUserProfileAsync(
                userId,
                cancellationToken: TestContext.Current.CancellationToken);

            return host;
        }
    }
}
