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

            await host.PlaySelectionAsync(host.ViewModel.Search.Tracks[0], host.ViewModel.Search.Tracks[1]);

            Assert.Equal(2, queue.Items.Count);
            Assert.False(queue.IsEmpty);
            Assert.True(queue.HasCurrentTrack);
            Assert.Equal(host.ViewModel.Search.Tracks[0].Id, queue.CurrentTrack?.Id);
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

            await host.PlaySelectionAsync(host.ViewModel.Search.Tracks[0], host.ViewModel.Search.Tracks[1]);

            Assert.Equal([host.ViewModel.Search.Tracks[1].Id], queue.Upcoming.Select(track => track.Id));
            Assert.True(queue.HasUpcoming);
            Assert.Equal("0 songs added to the queue", queue.UpcomingSummary);

            await host.ViewModel.PlayBack.PlayNextAsync(TestContext.Current.CancellationToken);

            Assert.Empty(queue.Upcoming);
            Assert.False(queue.HasUpcoming);
            Assert.Equal("0 songs added to the queue", queue.UpcomingSummary);
        }

        [Fact]
        public async Task RemoveCommandRequiresATrackWithAQueueEntry()
        {
            await using var host = await CreateSignedInHostAsync();
            await host.PlaySelectionAsync(host.ViewModel.Search.Tracks[0]);
            var searchRow = host.ViewModel.Search.Tracks[0];

            Assert.False(host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecute(null));
            Assert.False(host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecute(searchRow));
            Assert.True(host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecute(host.ViewModel.Queue.Items[0]));
        }

        [Fact]
        public async Task MoveCommandRequiresAMoveRequestParameter()
        {
            await using var host = await CreateSignedInHostAsync();
            await host.PlaySelectionAsync(host.ViewModel.Search.Tracks[0], host.ViewModel.Search.Tracks[1]);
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

            await host.PlaySelectionAsync(host.ViewModel.Search.Tracks[0]);

            Assert.True(notified > 0);
        }

        [Fact]
        public async Task AnonymousListenersCannotEditTheQueue()
        {
            var server = new LibraryServer();
            server.SearchTracks.Add(TestData.Track(1, owner: "owner", title: null));
            await using var host = new ViewModelHost(server, signedIn: false);
            await host.InitializeAsync();

            var queue = host.ViewModel.Queue;
            Assert.False(queue.IsSignedIn);
            Assert.True(queue.IsEmpty);
            Assert.False(queue.PlayNextCommand.CanExecute(host.ViewModel.Search.Tracks[0]));
            Assert.False(queue.AddToQueueCommand.CanExecute(host.ViewModel.Search.Tracks[0]));
        }

        static async Task<ViewModelHost> CreateSignedInHostAsync()
        {
            var server = new LibraryServer();
            server.SearchTracks.AddRange([
                TestData.Track(1, owner: "owner", title: null),
                TestData.Track(2, owner: "owner", title: null)
            ]);
            var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();
            return host;
        }
    }
}
