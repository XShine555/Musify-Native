using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Pages.Home
{
    public sealed class HomeViewModelFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            await HomeStateAndListenNowAsync();
            await SuccessfulSupersessionAsync();
            await AccountInvalidationAsync();
        }

        async Task HomeStateAndListenNowAsync()
        {
            var tracks = Enumerable.Range(1, 11).Select(index => TrackOf(index, $"Recent {index}")).ToArray();
            var mixes = Enumerable.Range(0, 7).Select(index => new Mix(
                Guid.Parse($"20000000-0000-0000-0000-{index + 1:000000000000}"),
                $"Mix {index + 1}", "Daily mix", index == 0 ? 0 : index, [])).ToArray();
            using var http = new HttpClient(new HomeHandler(tracks, mixes));
            var api = new MusifyApiClient(
                http,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TestAuthentication(new AuthenticatedUser("owner", "Owner")), NullLogger<MusifyApiClient>.Instance);
            using var session = new SessionState(new TestAuthentication(new AuthenticatedUser("owner", "Owner")));
            IReadOnlyList<TrackViewModel>? locallyPlayed = null;
            CollectionViewModel? playedMix = null;
            PlaybackContext? remoteContext = null;
            var localHome = CreateHome(api, session, hasRemotePlayback: false,
                playedTracks: played =>
                {
                    locallyPlayed = played;
                    return Task.CompletedTask;
                },
                playCollection: collection =>
                {
                    playedMix = collection;
                    return Task.CompletedTask;
                }, startRemote: null);

            using var localLease = session.Capture(
                requireSignedIn: true,
                cancellationToken: TestContext.Current.CancellationToken);
            var request = localHome.BeginLoad(localLease);
            Check(await localHome.LoadMixesAsync(request, localLease) == null, "Home loads mixes without error");
            var errors = await localHome.LoadListeningDataAsync(request, localLease);
            Check(errors.Count == 0 && localHome.RecentTracks.Count == 10 && localHome.Mixes.Count == 6,
                "Home keeps the ten most recent tracks and first six mixes");
            Check(localHome.HasHomeContent && localHome.HasRecentTracks && localHome.HasListeningStats
                  && localHome.HomeNewSongsText == "3"
                  && localHome.HomeListeningTimeText == "1h 1m"
                  && localHome.HomeStreakText == "4 days",
                "Home stats and derived labels reflect loaded history and listening data");
            Check(localHome.ListenNowCommand.CanExecute(null),
                "Listen now enables when Home has recent tracks or playable mixes");

            var playlists = Enumerable.Range(1, 3).Select(index => new CollectionViewModel(
                $"Playlist {index}",
                null,
                index,
                new InertViewModelActions(),
                playlist: null,
                album: null,
                mix: null,
                coverUrl: null,
                artistName: null)).ToArray();
            localHome.SetHomePlaylists(playlists);
            Check(localHome.HasHomePlaylists && localHome.HomePlaylists.SequenceEqual(playlists),
                "Home presents the library's first-three playlist projection");

            await localHome.ListenNowCommand.ExecuteAsync(null);
            Check(locallyPlayed?.Count == 10 && locallyPlayed[0].Title == "Recent 1" && playedMix == null,
                "Listen now chooses recent tracks before any available mix");
            localHome.RecentTracks.Clear();
            await localHome.ListenNowCommand.ExecuteAsync(null);
            Check(playedMix?.Title == "Mix 2", "Listen now falls back to the first playable mix when history is empty");

            var remoteHome = CreateHome(api, session, hasRemotePlayback: true,
                startRemote: (context, _) =>
                {
                    remoteContext = context;
                    return Task.CompletedTask;
                }, playedTracks: null, playCollection: null);
            var remoteRequest = remoteHome.BeginLoad(localLease);
            await remoteHome.LoadListeningDataAsync(remoteRequest, localLease);
            await remoteHome.ListenNowCommand.ExecuteAsync(null);

            Check(remoteContext is SelectionPlaybackContext remoteSelection && remoteSelection.TrackIds.Count == 10,
                "Listen now starts remote playback with the loaded recent-track selection");

            localHome.ClearForViewerChange();
            Check(!localHome.HasHomeContent && !localHome.HasListeningStats
                  && localHome.RecentTracks.Count == 0
                  && localHome.Mixes.Count == 0
                  && localHome.HomePlaylists.Count == 0
                  && localHome.ListeningTracksThisWeek == 0
                  && !localHome.ListenNowCommand.CanExecute(null),
                "Viewer reset clears Home history, mixes, playlist cards and listening stats");
        }

        async Task SuccessfulSupersessionAsync()
        {
            var firstHistory = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var oldTracks = new[] { TrackOf(10, "Old response") };
            var currentTracks = new[] { TrackOf(20, "Current response") };
            using var http = new HttpClient(new HomeHandler(currentTracks, [])
            {
                FirstHistoryTracks = oldTracks,
                FirstHistoryRequested = firstHistory,
                FirstHistoryGate = releaseFirst.Task
            });

            var authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            using var session = new SessionState(authentication);
            var api = new MusifyApiClient(http, new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") }, authentication, NullLogger<MusifyApiClient>.Instance);
            var home = CreateHome(api, session, hasRemotePlayback: false, playedTracks: null, playCollection: null, startRemote: null);
            using var lease = session.Capture(
                requireSignedIn: true,
                cancellationToken: TestContext.Current.CancellationToken);
            var older = home.BeginLoad(lease);
            var olderTask = home.LoadListeningDataAsync(older, lease);
            await firstHistory.Task.WaitAsync(TimeSpan.FromSeconds(3));

            var latest = home.BeginLoad(lease);
            await home.LoadListeningDataAsync(latest, lease);
            Check(home.RecentTracks.Single().Title == "Current response",
                "The latest Home request applies its successful history response");
            releaseFirst.SetResult();
            await olderTask;
            Check(home.RecentTracks.Single().Title == "Current response",
                "A delayed successful superseded history response cannot replace newer Home data");
        }

        async Task AccountInvalidationAsync()
        {
            var historyRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseHistory = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var http = new HttpClient(new HomeHandler([TrackOf(30, "Old account response")], [])
            {
                FirstHistoryRequested = historyRequested,
                FirstHistoryGate = releaseHistory.Task
            });

            var authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            using var session = new SessionState(authentication);
            var api = new MusifyApiClient(http, new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") }, authentication, NullLogger<MusifyApiClient>.Instance);
            var home = CreateHome(api, session, hasRemotePlayback: false, playedTracks: null, playCollection: null, startRemote: null);
            session.Changed += _ => home.InvalidatePendingRequests();
            using var lease = session.Capture(
                requireSignedIn: true,
                cancellationToken: TestContext.Current.CancellationToken);
            var request = home.BeginLoad(lease);
            var load = home.LoadListeningDataAsync(request, lease);
            await historyRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));

            authentication.SetUser(new AuthenticatedUser("next-owner", "Next owner"));
            releaseHistory.SetResult();
            try
            {
                await load;
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested) { }

            Check(home.RecentTracks.Count == 0 && !home.HasListeningStats,
                "A successful delayed response cannot repopulate Home after synchronous account invalidation");
        }

        static HomeViewModel CreateHome(MusifyApiClient api, SessionState session, bool hasRemotePlayback,
            Func<IReadOnlyList<TrackViewModel>, Task>? playedTracks,
            Func<CollectionViewModel, Task>? playCollection,
            Func<PlaybackContext, PlaybackStart, Task>? startRemote) =>
            new HomeViewModel(api,
                track => new TrackViewModel(
                    track,
                    new InertViewModelActions(),
                    new TrackRowOptions(IsLiked: false, CoverUrl: null, QueueEntryId: null)),
                new CollectionPlayActions(playCollection ?? (_ => Task.CompletedTask)),
                playedTracks ?? (_ => Task.CompletedTask),
                startRemote ?? ((_, _) => Task.CompletedTask),
                hasRemotePlayback, session,
                new RelayCommand(() => { }), new RelayCommand(() => { }));

        sealed class CollectionPlayActions(Func<CollectionViewModel, Task> play) : ICollectionActions
        {
            public Task OpenAsync(CollectionViewModel collection, CancellationToken cancellationToken) => Task.CompletedTask;

            public Task PlayAsync(CollectionViewModel collection, CancellationToken cancellationToken) => play(collection);
        }

        static Track TrackOf(int index, string title) => new Track(
            Guid.Parse($"10000000-0000-0000-0000-{index:000000000000}"), title, "Test artist", TrackAudioStatus.Completed, 180, 0,
            DateTime.UnixEpoch, DateTime.UnixEpoch, "owner", [], IsExplicit: false);
    }
}
