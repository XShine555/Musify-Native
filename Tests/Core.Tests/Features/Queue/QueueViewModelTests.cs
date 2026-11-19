using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Features.Queue
{
    /// <summary>The queue panel: its items, empty state, and the remove and move commands.</summary>
    public sealed class QueueViewModelTests
    {
        [Fact]
        public async Task ItemsMirrorThePlaybackQueueAndEmptyStateFollowsIt()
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

            await host.ViewModel.Playback.PlayTracksAsync([
                host.ViewModel.ExploreTracks[0],
                host.ViewModel.ExploreTracks[1]
            ]);

            Assert.Equal(2, queue.Items.Count);
            Assert.False(queue.IsEmpty);
            Assert.True(queue.HasCurrentTrack);
            Assert.Same(host.ViewModel.ExploreTracks[0], queue.CurrentTrack);
            Assert.True(emptyChanges >= 1);

            await host.ViewModel.Playback.ResetPrivateStateAsync();

            Assert.Empty(queue.Items);
            Assert.True(queue.IsEmpty);
            Assert.False(queue.HasCurrentTrack);
        }

        [Fact]
        public async Task RemoveCommandRequiresATrackWithAQueueEntry()
        {
            await using var host = await CreateSignedInHostAsync();
            await host.ViewModel.Playback.PlayTracksAsync([host.ViewModel.ExploreTracks[0]]);
            var localRow = host.ViewModel.ExploreTracks[0];

            Assert.False(host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecute(null));
            Assert.False(host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecute(localRow));
        }

        [Fact]
        public async Task MoveCommandRequiresAMoveRequestParameter()
        {
            await using var host = await CreateSignedInHostAsync();
            await host.ViewModel.Playback.PlayTracksAsync([
                host.ViewModel.ExploreTracks[0],
                host.ViewModel.ExploreTracks[1]
            ]);
            var request = new QueueEntryMoveRequest(Guid.NewGuid(), Guid.NewGuid());

            Assert.False(host.ViewModel.Queue.MoveQueueEntryCommand.CanExecute(null));
            Assert.True(host.ViewModel.Queue.MoveQueueEntryCommand.CanExecute(request));
        }

        [Fact]
        public async Task QueueCommandsReevaluateWhenPlaybackChanges()
        {
            await using var host = await CreateSignedInHostAsync();
            var notified = 0;
            host.ViewModel.Queue.RemoveQueueEntryCommand.CanExecuteChanged += (_, _) => notified++;
            host.ViewModel.Queue.MoveQueueEntryCommand.CanExecuteChanged += (_, _) => notified++;

            await host.ViewModel.Playback.PlayTracksAsync([host.ViewModel.ExploreTracks[0]]);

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
                remoteQueue: null,
                playback: null,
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
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: null, playback: null, dispatcher: null);
            await host.InitializeAsync();
            return host;
        }
    }
}
