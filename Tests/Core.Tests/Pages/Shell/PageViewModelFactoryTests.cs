using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class PageViewModelFactoryTests
    {
        [Fact]
        public async Task SharedPagesAnswerTheViewModelOfTheirFeature()
        {
            await using var host = await CreateHostAsync();
            var pages = host.Composition.PageViewModels;

            Assert.Same(host.ViewModel.Home, pages.Create(NativeRoute.Home));
            Assert.Same(host.ViewModel.Library, pages.Create(NativeRoute.Library));
            Assert.Same(host.ViewModel.TrackEditor, pages.Create(NativeRoute.TrackEditor));
            Assert.Same(host.ViewModel.Albums, pages.Create(NativeRoute.Albums));
            Assert.Same(host.ViewModel.Music, pages.Create(NativeRoute.Music));
            Assert.Same(host.ViewModel.Admin.Songs, pages.Create(NativeRoute.AdminSongs));
            Assert.Same(host.ViewModel.Results, pages.Create(NativeRoute.Search));
            Assert.Same(host.ViewModel.Favorites, pages.Create(NativeRoute.Favorites));
            Assert.Same(host.ViewModel.NowPlaying, pages.Create(NativeRoute.Queue));
            Assert.Same(host.ViewModel.Notifications, pages.Create(NativeRoute.Notifications));
            Assert.Same(host.ViewModel.AlbumEditor, pages.Create(NativeRoute.AlbumEditor));
            Assert.Same(host.ViewModel.PlaylistEditor, pages.Create(NativeRoute.PlaylistEditor));
        }

        [Fact]
        public async Task PagesThatLiveOneNavigationGetANewViewModelEachTime()
        {
            await using var host = await CreateHostAsync();
            var pages = host.Composition.PageViewModels;

            Assert.NotSame(pages.Create(NativeRoute.UserProfile), pages.Create(NativeRoute.UserProfile));
            Assert.NotSame(pages.Create(NativeRoute.Collection), pages.Create(NativeRoute.Collection));
            Assert.NotSame(pages.Create(NativeRoute.Upload), pages.Create(NativeRoute.Upload));
            Assert.IsType<UserProfilePageViewModel>(pages.Create(NativeRoute.UserProfile));
            Assert.IsType<CollectionDetailViewModel>(pages.Create(NativeRoute.Collection));
            Assert.IsType<UploadViewModel>(pages.Create(NativeRoute.Upload));
        }

        [Fact]
        public async Task TheAccountRouteIsNoPage()
        {
            await using var host = await CreateHostAsync();

            Assert.Throws<ArgumentOutOfRangeException>(() => host.Composition.PageViewModels.Create(NativeRoute.Account));
        }

        [Fact]
        public async Task AdministrationRoutesNeedAnAdministrator()
        {
            await using var host = await CreateHostAsync();

            Assert.False(host.Navigation.Navigate(NativeRoute.AdminSongs, recordHistory: true));
            Assert.Equal(NativeRoute.Home, host.Navigation.CurrentRoute);
            Assert.True(host.Navigation.Navigate(NativeRoute.Library, recordHistory: true));
        }

        [Fact]
        public async Task AnUploadInProgressKeepsItsPage()
        {
            await using var host = await CreateHostAsync();
            var uploadResponse = new TaskCompletionSource();
            host.Server.PathGates["/api/tracks/upload-urls"] = uploadResponse.Task;
            host.Navigation.Navigate(NativeRoute.Upload, recordHistory: true);
            var upload = Assert.IsType<UploadViewModel>(host.Composition.PageViewModels.Create(NativeRoute.Upload));
            var draft = upload.Batch.Add(TestUploads.Audio("track.mp3", size: 3));
            draft.Cover = TestUploads.Cover(size: 3, name: "cover.png");
            draft.Tags = ["Pop"];

            var uploading = upload.UploadCommand.ExecuteAsync(null);
            var leftWhileUploading = host.Navigation.Navigate(NativeRoute.Library, recordHistory: true);
            uploadResponse.SetResult();
            await uploading;
            var leftAfterUploading = host.Navigation.Navigate(NativeRoute.Library, recordHistory: true);

            Assert.False(leftWhileUploading);
            Assert.True(leftAfterUploading);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var host = new ViewModelHost(new LibraryServer(), signedIn: true);
            await host.InitializeAsync();

            return host;
        }
    }
}
