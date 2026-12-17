using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Pages.Home
{
    public sealed class HomeViewModelFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            await HomeStateAsync();
            await SuccessfulSupersessionAsync();
            await AccountInvalidationAsync();
        }

        async Task HomeStateAsync()
        {
            var tracks = Enumerable.Range(1, 11).Select(index => TrackOf(index, $"Recent {index}")).ToArray();
            var mixes = Enumerable.Range(0, 7).Select(index => new Mix(
                Guid.Parse($"20000000-0000-0000-0000-{index + 1:000000000000}"),
                $"Mix {index + 1}", "Daily mix", index == 0 ? 0 : index, [])).ToArray();
            using var http = new HttpClient(new HomeHandler(tracks, mixes));
            var api = new MusifyApiClient(
                http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TestAuthentication(new AuthenticatedUser("owner", "Owner")),
                NullLoggerFactory.Instance);
            using var session = new SessionState(new TestAuthentication(new AuthenticatedUser("owner", "Owner")), NullLogger<SessionState>.Instance);
            using var store = TestLibrary.CreateStore(api, session);
            using var library = TestLibrary.Create(api, session, store);
            var playlists = Enumerable.Range(1, 4).Select(index => new CollectionViewModel(
                $"Playlist {index}",
                null,
                index,
                new InertViewModelActions(),
                playlist: null,
                album: null,
                mix: null,
                cover: null,
                artistName: null)).ToArray();
            foreach (var playlist in playlists)
                library.Playlists.Add(playlist);
            var localHome = CreateHome(api, session, library);

            using var localLease = session.Capture(
                AuthRequirement.Required,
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

            Check(localHome.HasHomePlaylists && localHome.HomePlaylists.SequenceEqual(playlists.Take(3)),
                "Home presents the library's first-three playlist projection");

            localHome.ClearForViewerChange();
            Check(!localHome.HasHomeContent && !localHome.HasListeningStats
                  && localHome.RecentTracks.Count == 0
                  && localHome.Mixes.Count == 0
                  && localHome.HomePlaylists.Count == 0
                  && localHome.ListeningTracksThisWeek == 0,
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
            using var session = new SessionState(authentication, NullLogger<SessionState>.Instance);
            var api = new MusifyApiClient(
                http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                authentication,
                NullLoggerFactory.Instance);
            using var store = TestLibrary.CreateStore(api, session);
            using var library = TestLibrary.Create(api, session, store);
            var home = CreateHome(api, session, library);
            using var lease = session.Capture(
                AuthRequirement.Required,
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
            using var session = new SessionState(authentication, NullLogger<SessionState>.Instance);
            var api = new MusifyApiClient(
                http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                authentication,
                NullLoggerFactory.Instance);
            using var store = TestLibrary.CreateStore(api, session);
            using var library = TestLibrary.Create(api, session, store);
            var home = CreateHome(api, session, library);
            session.Changed += _ => home.InvalidatePendingRequests();
            using var lease = session.Capture(
                AuthRequirement.Required,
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

        static HomeViewModel CreateHome(MusifyApiClient api, SessionState session, LibraryViewModel library) =>
            new HomeViewModel(
                api,
                library,
                library,
                session,
                new DirectLoadingScope(),
                new PlayBackSources());

        sealed class InertCollectionActions : ICollectionActions
        {
            public Task OpenAsync(CollectionViewModel collection, CancellationToken cancellationToken) => Task.CompletedTask;

            public Task PlayAsync(CollectionViewModel collection, CancellationToken cancellationToken) => Task.CompletedTask;
        }

        static Track TrackOf(int index, string title) => new Track(
            Guid.Parse($"10000000-0000-0000-0000-{index:000000000000}"), title, "Test artist", TrackAudioStatus.Completed, 180, 0,
            DateTime.UnixEpoch, DateTime.UnixEpoch, "owner", [], IsExplicit: false);
    }
}
