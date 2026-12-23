using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Pages.Queue
{
    public sealed class QueueViewModelTests
    {
        [Fact]
        public async Task ItemsMirrorThePlayBackQueueAndEmptyStateFollowsIt()
        {
            await using var host = await CreateSignedInHostAsync();
            var queue = host.ViewModel.Queue;
            var emptyChanges = 0;
            queue.PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.PropertyName == nameof(queue.IsEmpty))
                    emptyChanges++;
            };

            Assert.True(queue.IsEmpty);

            await host.ViewModel.PlayBack.PlayTracksAsync([
                host.ViewModel.Search.Tracks[0],
                host.ViewModel.Search.Tracks[1]
            ], TestContext.Current.CancellationToken);

            Assert.Equal(2, queue.Items.Count);
            Assert.False(queue.IsEmpty);
            Assert.True(queue.HasCurrentTrack);
            Assert.Same(host.ViewModel.Search.Tracks[0], queue.CurrentTrack);
            Assert.True(emptyChanges >= 1);

            await host.ViewModel.PlayBack.ResetPrivateStateAsync(TestContext.Current.CancellationToken);

            Assert.Empty(queue.Items);
            Assert.True(queue.IsEmpty);
            Assert.False(queue.HasCurrentTrack);
        }

        [Fact]
        public async Task UpcomingListsOnlyTheTracksAfterTheCurrentOne()
        {
            await using var host = await CreateSignedInHostAsync();
            var queue = host.ViewModel.Queue;

            Assert.False(queue.HasUpcoming);

            await host.ViewModel.PlayBack.PlayTracksAsync([
                host.ViewModel.Search.Tracks[0],
                host.ViewModel.Search.Tracks[1]
            ], TestContext.Current.CancellationToken);

            Assert.Equal(new[] { host.ViewModel.Search.Tracks[1] }, queue.Upcoming.ToArray());
            Assert.True(queue.HasUpcoming);
            Assert.Equal("0 songs added to the queue", queue.UpcomingSummary);

            await host.ViewModel.PlayBack.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.Empty(queue.Upcoming);
            Assert.False(queue.HasUpcoming);
            Assert.Equal("0 songs added to the queue", queue.UpcomingSummary);
        }

        [Fact]
        public async Task QueueEditsNeedARemoteQueue()
        {
            await using var host = await CreateSignedInHostAsync();
            await host.ViewModel.PlayBack.PlayTracksAsync([
                host.ViewModel.Search.Tracks[0],
                host.ViewModel.Search.Tracks[1]
            ], TestContext.Current.CancellationToken);
            var queue = host.ViewModel.Queue;

            Assert.False(queue.PlayNextCommand.CanExecute(host.ViewModel.Search.Tracks[1]));
            Assert.False(queue.AddToQueueCommand.CanExecute(host.ViewModel.Search.Tracks[1]));
            Assert.False(queue.ClearUpcomingCommand.CanExecute(null));
        }

        [Fact]
        public async Task RemoveCommandRequiresATrackWithAQueueEntry()
        {
            await using var host = await CreateSignedInHostAsync();
            await host.ViewModel.PlayBack.PlayTracksAsync([host.ViewModel.Search.Tracks[0]], TestContext.Current.CancellationToken);
            var localRow = host.ViewModel.Search.Tracks[0];

            Assert.False(host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecute(null));
            Assert.False(host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecute(localRow));
        }

        [Fact]
        public async Task MoveCommandRequiresAMoveRequestParameter()
        {
            await using var host = await CreateSignedInHostAsync();
            await host.ViewModel.PlayBack.PlayTracksAsync([
                host.ViewModel.Search.Tracks[0],
                host.ViewModel.Search.Tracks[1]
            ], TestContext.Current.CancellationToken);
            var request = new QueueEntryMoveRequest(Guid.NewGuid(), Guid.NewGuid());

            Assert.False(host.ViewModel.Queue.MoveQueueEntryCommand.CanExecute(null));
            Assert.True(host.ViewModel.Queue.MoveQueueEntryCommand.CanExecute(request));
        }

        [Fact]
        public async Task QueueCommandsReevaluateWhenPlayBackChanges()
        {
            await using var host = await CreateSignedInHostAsync();
            var notified = 0;
            host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecuteChanged += (_, _) => notified++;
            host.ViewModel.Queue.MoveQueueEntryCommand.CanExecuteChanged += (_, _) => notified++;

            await host.ViewModel.PlayBack.PlayTracksAsync([host.ViewModel.Search.Tracks[0]], TestContext.Current.CancellationToken);

            Assert.True(notified > 0);
        }

        [Fact]
        public async Task AnonymousQueueReportsNotSignedIn()
        {
            var server = new LibraryServer();
            server.SearchTracks.Add(TestData.Track(1, owner: "owner", title: null));
            await using var host = new ViewModelHost(
                server,
                signedIn: false,
                remoteQueue: new LocalOnlyQueue(),
                playBack: null,
                dispatcher: null);
            await host.InitializeAsync();

            Assert.False(host.ViewModel.Queue.IsSignedIn);
            Assert.True(host.ViewModel.Queue.IsEmpty);
        }

        static async Task<ViewModelHost> CreateSignedInHostAsync()
        {
            var server = new LibraryServer();
            server.SearchTracks.AddRange([
                TestData.Track(1, owner: "owner", title: null),
                TestData.Track(2, owner: "owner", title: null)
            ]);
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            await host.InitializeAsync();
            return host;
        }
    }
}
