using System.ComponentModel;
using Musify.Native.Core.Features.Player;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Features.Player
{
    /// <summary>The player bar's commands and displayed state, driven through the real playback coordinator.</summary>
    public sealed class PlayerViewModelTests
    {
        [Fact]
        public async Task AnonymousPlayerOnlyEnablesPlayOnceATrackIsCurrent()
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
            var player = host.ViewModel.Player;
            Assert.False(player.PlayPauseCommand.CanExecute(null));
            Assert.False(player.SeekCommand.CanExecute(null));

            await host.ViewModel.ExploreTracks[0].PlayCommand.ExecuteAsync();

            Assert.True(player.PlayPauseCommand.CanExecute(null));
            Assert.False(player.PreviousCommand.CanExecute(null));
            Assert.False(player.NextCommand.CanExecute(null));
            Assert.False(player.ToggleShuffleCommand.CanExecute(null));
            Assert.False(player.ToggleRepeatCommand.CanExecute(null));
            Assert.False(player.TakeOverPlaybackCommand.CanExecute(null));
            Assert.True(player.HasCurrentTrack);
            Assert.Equal(TestData.Track(1, owner: "owner", title: null).Id, player.CurrentTrack?.Id);
            Assert.True(player.IsPlaying);
        }

        [Fact]
        public async Task SignedInPlayerEnablesQueueNavigationAndNotifiesCommandChanges()
        {
            var server = new LibraryServer();
            server.SearchTracks.AddRange([
                TestData.Track(1, owner: "owner", title: null),
                TestData.Track(2, owner: "owner", title: null)
            ]);
            await using var host = new ViewModelHost(
                server,
                signedIn: true,
                remoteQueue: null,
                playback: null,
                dispatcher: null);
            await host.InitializeAsync();
            var player = host.ViewModel.Player;
            var notified = 0;
            player.NextCommand.CanExecuteChanged += (_, _) => notified++;

            await host.ViewModel.Playback.PlayTracksAsync([
                host.ViewModel.ExploreTracks[0],
                host.ViewModel.ExploreTracks[1]
            ]);

            Assert.True(player.NextCommand.CanExecute(null));
            Assert.True(player.PreviousCommand.CanExecute(null));
            Assert.True(player.ToggleShuffleCommand.CanExecute(null));
            Assert.True(player.ToggleRepeatCommand.CanExecute(null));
            Assert.True(notified > 0);
        }

        [Fact]
        public async Task EngineProgressIsForwardedAsFormattedPropertyChanges()
        {
            var server = new LibraryServer();
            server.SearchTracks.Add(TestData.Track(1, owner: "owner", title: null));
            await using var host = new ViewModelHost(
                server,
                signedIn: true,
                remoteQueue: null,
                playback: null,
                dispatcher: null);
            await host.InitializeAsync();
            var changed = new List<string?>();
            host.ViewModel.Player.PropertyChanged += (_, eventArgs) => changed.Add(eventArgs.PropertyName);
            await host.ViewModel.ExploreTracks[0].PlayCommand.ExecuteAsync();

            host.Playback.Advance(65);

            Assert.Equal("1:05", host.ViewModel.Player.PositionText);
            Assert.Equal("3:20", host.ViewModel.Player.DurationText);
            Assert.Contains(nameof(PlayerViewModel.PositionText), changed);
        }

        [Fact]
        public async Task VolumeIsForwardedToTheEngineAndClamped()
        {
            await using var host = new ViewModelHost(
                new LibraryServer(),
                signedIn: true,
                remoteQueue: null,
                playback: null,
                dispatcher: null);
            await host.InitializeAsync();

            host.ViewModel.Player.Volume = 0.25;
            host.ViewModel.Player.Volume = 9;

            Assert.Equal(new double[] { 0.25, 1 }, host.Playback.Volumes);
            Assert.Equal(1, host.ViewModel.Player.Volume);
        }

        [Fact]
        public async Task SeekCommandSeeksToThePendingPositionOnlyWhileATrackIsCurrent()
        {
            var server = new LibraryServer();
            server.SearchTracks.Add(TestData.Track(1, owner: "owner", title: null));
            await using var host = new ViewModelHost(
                server,
                signedIn: true,
                remoteQueue: null,
                playback: null,
                dispatcher: null);
            await host.InitializeAsync();
            var player = host.ViewModel.Player;
            Assert.False(player.SeekCommand.CanExecute(null));

            await host.ViewModel.ExploreTracks[0].PlayCommand.ExecuteAsync();
            player.SeekPositionSeconds = 30;
            Assert.True(player.SeekCommand.CanExecute(null));
            await player.SeekCommand.ExecuteAsync();

            Assert.Equal(new double[] { 30 }, host.Playback.Seeks);
        }

        [Fact]
        public async Task PlaybackStateFollowsTheAccountWhenItSignsOut()
        {
            var server = new LibraryServer();
            server.SearchTracks.Add(TestData.Track(1, owner: "owner", title: null));
            await using var host = new ViewModelHost(
                server,
                signedIn: true,
                remoteQueue: null,
                playback: null,
                dispatcher: null);
            await host.InitializeAsync();
            Assert.True(host.ViewModel.Player.IsSignedIn);

            await host.Authentication.SignOutAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.False(host.ViewModel.Player.IsSignedIn);
            Assert.False(host.ViewModel.Player.CanTakeOver);
        }
    }
}
