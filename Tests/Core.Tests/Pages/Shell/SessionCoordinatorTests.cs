using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.PlayBack;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class SessionCoordinatorTests
    {
        [Fact]
        public async Task HomeAndLibraryAppearWhileTheSearchPageStillLoads()
        {
            var searchGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var server = new LibraryServer { TrackSearchGate = searchGate.Task };
            server.Likes.Add(LibrarySeed.Track(1, "Alpha", status: TrackAudioStatus.Completed));
            await using var host = CreateHost(server, dispatcher: null);

            var initialization = host.InitializeAsync();
            await WaitUntilAsync(() => host.ViewModel.Library.IsContentLoaded && !host.ViewModel.Home.ContentLoad.IsPending);

            Assert.False(initialization.IsCompleted);
            Assert.False(host.ViewModel.Library.ContentLoad.IsPending);
            Assert.Single(host.ViewModel.Library.FavoriteTracks);

            searchGate.SetResult();
            await initialization;
        }

        [Fact]
        public async Task AnAnonymousStartDoesNotAskForTheSignedInQueue()
        {
            var authentication = new TestAuthentication(null);
            var remote = new RemoteQueueClient(
                new HttpClient(new RemoteQueueHandler()),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                authentication,
                TestDevice.Create(),
                new NoPlayBackPresence(),
                NullLogger<RemoteQueueClient>.Instance);
            await using var host = new ViewModelHost(
                new LibraryServer(),
                signedIn: false,
                remote,
                playBack: null,
                dispatcher: null);

            await host.InitializeAsync();

            Assert.False(host.ViewModel.Shell.HasError);
        }

        [Fact]
        public async Task ABackgroundFailureReachesTheScreenThroughTheDispatcher()
        {
            var dispatcher = new QueuedDispatcher();
            await using var host = CreateHost(new LibraryServer(), dispatcher);

            host.ViewModel.Background.Run(_ => throw new HttpRequestException("offline"), "Fail");

            Assert.False(host.ViewModel.Shell.HasError);
            dispatcher.RunPending();
            Assert.True(host.ViewModel.Shell.HasError);
        }

        static ViewModelHost CreateHost(LibraryServer server, QueuedDispatcher? dispatcher) => new ViewModelHost(
            server,
            signedIn: true,
            remoteQueue: new InMemoryRemoteQueue(),
            playBack: null,
            dispatcher);

        static async Task WaitUntilAsync(Func<bool> condition)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!condition())
                await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
        }
    }
}
