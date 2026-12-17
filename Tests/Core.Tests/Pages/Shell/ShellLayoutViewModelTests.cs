using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class ShellLayoutViewModelTests
    {
        [Fact]
        public async Task TheAlbumEditorRouteOpensTheAlbumEditorState()
        {
            await using var host = await CreateHostAsync();
            var layout = host.ViewModel.Layout;
            var changed = new List<string?>();
            layout.PropertyChanged += (_, eventArgs) => changed.Add(eventArgs.PropertyName);

            Assert.False(layout.IsAlbumEditorOpen);

            host.Navigation.Navigate(NativeRoute.AlbumEditor, recordHistory: true);

            Assert.True(layout.IsAlbumEditorOpen);
            Assert.Contains(nameof(layout.IsAlbumEditorOpen), changed);

            host.Navigation.Navigate(NativeRoute.Library, recordHistory: true);

            Assert.False(layout.IsAlbumEditorOpen);
        }

        [Fact]
        public async Task TheUploadPageHasDraftsOnceAFileWasAdded()
        {
            await using var host = await CreateHostAsync();
            var layout = host.ViewModel.Layout;
            var upload = Assert.IsType<UploadViewModel>(host.Composition.PageViewModels.Create(NativeRoute.Upload));

            Assert.False(layout.HasUploadDrafts);

            var draft = upload.Batch.Add(TestUploads.Audio("track.mp3", size: 3));

            Assert.True(layout.HasUploadDrafts);

            upload.Batch.Remove(draft);

            Assert.False(layout.HasUploadDrafts);
        }

        [Fact]
        public async Task LeavingTheUploadPageForgetsItsDrafts()
        {
            await using var host = await CreateHostAsync();
            var layout = host.ViewModel.Layout;
            var upload = Assert.IsType<UploadViewModel>(host.Composition.PageViewModels.Create(NativeRoute.Upload));
            upload.Batch.Add(TestUploads.Audio("track.mp3", size: 3));

            host.Composition.PageViewModels.Create(NativeRoute.Library);

            Assert.False(layout.HasUploadDrafts);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var host = new ViewModelHost(
                new LibraryServer(),
                signedIn: true,
                remoteQueue: new LocalOnlyQueue(),
                playBack: null,
                dispatcher: null);
            await host.InitializeAsync();

            return host;
        }
    }
}
