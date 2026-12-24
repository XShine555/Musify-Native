using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.PlayBack;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Pages.Library
{
    public sealed class CollectionLoadingTests
    {
        [Fact]
        public async Task ALongPlaylistShowsItsFirstPageBeforeTheRestArrives()
        {
            var remaining = new TaskCompletionSource<Page<Track>>();
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            var playlist = Assert.Single(library.Playlists);
            var firstPageShown = WaitForTracksAsync(library);

            host.Server.PlaylistPage = pageNumber => pageNumber == 1 ? Task.FromResult(CreatePage(1)) : remaining.Task;
            var opening = library.OpenAsync(playlist, TestContext.Current.CancellationToken);
            await firstPageShown.WaitAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["Track 1"], playlist.Tracks.Select(track => track.Title));
            Assert.False(opening.IsCompleted);

            remaining.SetResult(CreatePage(2));
            await opening;

            Assert.Equal(["Track 1", "Track 2"], playlist.Tracks.Select(track => track.Title));
            Assert.False(playlist.TracksLoad.IsPending);
        }

        [Fact]
        public async Task PlayingFromAPartialPlaylistWaitsForTheWholePlaylist()
        {
            var remaining = new TaskCompletionSource<Page<Track>>();
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            var playlist = Assert.Single(library.Playlists);
            var firstPageShown = WaitForTracksAsync(library);

            host.Server.PlaylistPage = pageNumber => pageNumber == 1 ? Task.FromResult(CreatePage(1)) : remaining.Task;
            var opening = library.OpenAsync(playlist, TestContext.Current.CancellationToken);
            await firstPageShown.WaitAsync(TestContext.Current.CancellationToken);
            var playing = library.PlayAsync(playlist.Tracks[0], TestContext.Current.CancellationToken);

            Assert.False(playing.IsCompleted);

            remaining.SetResult(CreatePage(2));
            await opening;
            await playing;

            Assert.Equal(["Track 2"], host.ViewModel.Queue.Upcoming.Select(track => track.Title));
        }

        [Fact]
        public async Task PlayingFromAPartialPlaylistStartsTheRemoteQueueAtOnce()
        {
            var remaining = new TaskCompletionSource<Page<Track>>();
            var commands = new List<string>();
            await using var host = await CreateRemoteHostAsync(commands);
            var library = host.ViewModel.Library;
            var playlist = Assert.Single(library.Playlists);
            var firstPageShown = WaitForTracksAsync(library);
            host.Server.PlaylistPage = pageNumber => pageNumber == 1 ? Task.FromResult(CreatePage(1)) : remaining.Task;
            var opening = library.OpenAsync(playlist, TestContext.Current.CancellationToken);
            await firstPageShown.WaitAsync(TestContext.Current.CancellationToken);

            await library.PlayAsync(playlist.Tracks[0], TestContext.Current.CancellationToken);

            Assert.False(opening.IsCompleted);
            Assert.Equal("Start", PlayBackSnapshotFactory.OperationType(commands[0]));
            remaining.SetResult(CreatePage(2));
            await opening;
        }

        [Fact]
        public async Task AMixShowsItsSongsWithoutRequestingEachOne()
        {
            var item = new MixItem(TestData.Track(9, owner: "other", title: null).Id, "Mixed song", "Someone", 95, 3);
            await using var host = await CreateHostAsync();

            var collection = await OpenMixAsync(host, item);

            var track = Assert.Single(collection.Tracks);
            Assert.Equal("Mixed song", track.Title);
            Assert.True(track.CanPlay);
            Assert.DoesNotContain(
                host.Server.Requests,
                request => request.Path == $"/api/tracks/{track.Id:D}");
        }

        [Fact]
        public async Task AMixKeepsTheFullDetailsOfALibraryTrack()
        {
            var owned = LibrarySeed.Track(1, "Own song", TrackAudioStatus.Processing, "Rock");
            await using var host = await CreateHostAsync(owned);

            var collection = await OpenMixAsync(host, new MixItem(owned.Id, "Own song", "Artist", 120, 0));

            var track = Assert.Single(collection.Tracks).Track;
            Assert.Equal(TrackAudioStatus.Processing, track.AudioStatus);
            Assert.Equal(["Rock"], track.Tags);
        }

        static async Task<CollectionViewModel> OpenMixAsync(ViewModelHost host, MixItem item)
        {
            var mix = new Mix(
                Guid.Parse("40000000-0000-0000-0000-000000000001"),
                "Daily",
                Subtitle: null,
                ItemCount: 1,
                [item]);
            host.Server.Intercept = request => request.RequestUri?.AbsolutePath == $"/api/mixes/{mix.Id:D}"
                ? TestResponses.Json(mix, HttpStatusCode.OK)
                : null;
            var library = host.ViewModel.Library;
            var collection = new CollectionViewModel(
                mix.Title,
                mix.Subtitle,
                mix.ItemCount,
                library,
                playlist: null,
                album: null,
                mix: mix,
                cover: null,
                artistName: null);

            await library.OpenAsync(collection, TestContext.Current.CancellationToken);

            return collection;
        }

        static Task WaitForTracksAsync(LibraryViewModel library)
        {
            var shown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            library.CollectionTracksChanged += _ => shown.TrySetResult();

            return shown.Task;
        }

        static async Task<ViewModelHost> CreateHostAsync(params Track[] ownedTracks)
        {
            var server = new LibraryServer();
            server.OwnedTracks.AddRange(ownedTracks);
            server.OwnedPlaylists.Add(TestData.Playlist(1, "Long"));
            var host = new ViewModelHost(
                server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            await host.InitializeAsync();

            return host;
        }

        static async Task<ViewModelHost> CreateRemoteHostAsync(List<string> commands)
        {
            var device = TestDevice.Create();
            var handler = new RemoteQueueHandler
            {
                Handle = async (request, count, token) =>
                {
                    if (request.Method == HttpMethod.Post)
                        commands.Add(await request.Content!.ReadAsStringAsync(token));

                    return PlayBackSnapshotFactory.Respond(PlayBackSnapshotFactory.Create(
                        count,
                        [1],
                        1,
                        device.Id,
                        isPlaying: request.Method == HttpMethod.Post,
                        positionSeconds: 0,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
                }
            };
            var remote = new RemoteQueueClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TestAuthentication(new AuthenticatedUser(LibraryServer.OwnerId, "Owner")),
                device,
                new NoPlayBackPresence(),
                NullLogger<RemoteQueueClient>.Instance);
            var server = new LibraryServer();
            server.OwnedPlaylists.Add(TestData.Playlist(1, "Long"));
            var host = new ViewModelHost(server, signedIn: true, remote, playBack: null, dispatcher: null);
            await host.InitializeAsync();

            return host;
        }

        static Page<Track> CreatePage(int pageNumber) => new Page<Track>(
            [TestData.Track(pageNumber, owner: "other", title: null)],
            pageNumber,
            PageSize: 50,
            PageCount: 2,
            TotalItemCount: 2,
            HasPreviousPage: pageNumber > 1,
            HasNextPage: pageNumber < 2);
    }
}
