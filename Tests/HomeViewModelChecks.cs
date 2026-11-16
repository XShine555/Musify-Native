using System.Text;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Home;
using Native.Core.Models;
using Native.Core.Playback;
using Native.Core.Services;
using Native.Core.ViewModels;

namespace Native.Tests;

internal static class HomeViewModelChecks
{
    public static async Task RunAsync()
    {
        await HomeStateAndListenNowAsync();
        await SuccessfulSupersessionAsync();
        await AccountInvalidationAsync();
    }

    private static async Task HomeStateAndListenNowAsync()
    {
        var tracks = Enumerable.Range(1, 11).Select(index => TrackOf(index, $"Recent {index}")).ToArray();
        var mixes = Enumerable.Range(0, 7).Select(index => new Mix(Guid.Parse($"20000000-0000-0000-0000-{index + 1:000000000000}"),
            $"Mix {index + 1}", "Daily mix", index == 0 ? 0 : index, [])).ToArray();
        using var http = new HttpClient(new HomeHandler(tracks, mixes));
        var api = new MusifyApiClient(http, new(new Uri("https://musify.test/api/")), new HomeAuthentication());
        var signedIn = true;
        var userId = "owner";
        var generation = 0;
        IReadOnlyList<TrackViewModel>? locallyPlayed = null;
        CollectionViewModel? playedMix = null;
        PlaybackContext? remoteContext = null;
        var localHome = CreateHome(api, () => signedIn, () => userId, () => generation, false,
            playedTracks: played => { locallyPlayed = played; return Task.CompletedTask; },
            playCollection: collection => { playedMix = collection; return Task.CompletedTask; });

        var request = localHome.BeginLoad(userId, generation);
        Check(await localHome.LoadMixesAsync(request, CancellationToken.None) is null, "Home loads mixes without error");
        var errors = await localHome.LoadListeningDataAsync(request, CancellationToken.None);
        Check(errors.Count == 0 && localHome.RecentTracks.Count == 10 && localHome.Mixes.Count == 6,
            "Home keeps the ten most recent tracks and first six mixes");
        Check(localHome.HasHomeContent && localHome.HasRecentTracks && localHome.HasListeningStats &&
              localHome.HomeNewSongsText == "3" && localHome.HomeListeningTimeText == "1h 1m" && localHome.HomeStreakText == "4 days",
            "Home stats and derived labels reflect loaded history and listening data");
        Check(localHome.ListenNowCommand.CanExecute(null), "Listen now enables when Home has recent tracks or playable mixes");

        var playlists = Enumerable.Range(1, 3).Select(index => new CollectionViewModel($"Playlist {index}", null, index,
            _ => Task.CompletedTask, _ => Task.CompletedTask)).ToArray();
        localHome.SetHomePlaylists(playlists);
        Check(localHome.HasHomePlaylists && localHome.HomePlaylists.SequenceEqual(playlists), "Home presents the library's first-three playlist projection");

        await localHome.ListenNowCommand.ExecuteAsync(null);
        Check(locallyPlayed?.Count == 10 && locallyPlayed[0].Title == "Recent 1" && playedMix is null,
            "Listen now chooses recent tracks before any available mix");
        localHome.RecentTracks.Clear();
        await localHome.ListenNowCommand.ExecuteAsync(null);
        Check(playedMix?.Title == "Mix 2", "Listen now falls back to the first playable mix when history is empty");

        var remoteHome = CreateHome(api, () => signedIn, () => userId, () => generation, true,
            startRemote: (context, _) => { remoteContext = context; return Task.CompletedTask; });
        var remoteRequest = remoteHome.BeginLoad(userId, generation);
        await remoteHome.LoadListeningDataAsync(remoteRequest, CancellationToken.None);
        await remoteHome.ListenNowCommand.ExecuteAsync(null);
        Check(remoteContext is SelectionPlaybackContext { TrackIds.Count: 10 },
            "Listen now starts remote playback with the loaded recent-track selection");

        localHome.ClearForViewerChange();
        Check(!localHome.HasHomeContent && !localHome.HasListeningStats && localHome.RecentTracks.Count == 0 &&
              localHome.Mixes.Count == 0 && localHome.HomePlaylists.Count == 0 && localHome.ListeningTracksThisWeek == 0 &&
              !localHome.ListenNowCommand.CanExecute(null),
            "Viewer reset clears Home history, mixes, playlist cards and listening stats");
        Console.WriteLine("PASS: Home state, projection, viewer reset and Listen now choices.");
    }

    private static async Task SuccessfulSupersessionAsync()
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
        var api = new MusifyApiClient(http, new(new Uri("https://musify.test/api/")), new HomeAuthentication());
        var home = CreateHome(api, () => true, () => "owner", () => 0, false);
        var older = home.BeginLoad("owner", 0);
        var olderTask = home.LoadListeningDataAsync(older, CancellationToken.None);
        await firstHistory.Task.WaitAsync(TimeSpan.FromSeconds(3));

        var latest = home.BeginLoad("owner", 0);
        await home.LoadListeningDataAsync(latest, CancellationToken.None);
        Check(home.RecentTracks.Single().Title == "Current response", "The latest Home request applies its successful history response");
        releaseFirst.SetResult();
        await olderTask;
        Check(home.RecentTracks.Single().Title == "Current response", "A delayed successful superseded history response cannot replace newer Home data");
    }

    private static async Task AccountInvalidationAsync()
    {
        var historyRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseHistory = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var http = new HttpClient(new HomeHandler([TrackOf(30, "Old account response")], [])
        {
            FirstHistoryRequested = historyRequested,
            FirstHistoryGate = releaseHistory.Task
        });
        var api = new MusifyApiClient(http, new(new Uri("https://musify.test/api/")), new HomeAuthentication());
        var userId = "owner";
        var generation = 0;
        var home = CreateHome(api, () => true, () => userId, () => generation, false);
        var request = home.BeginLoad(userId, generation);
        var load = home.LoadListeningDataAsync(request, CancellationToken.None);
        await historyRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));

        // The root increments this generation and invalidates Home before posting its UI-dispatched account handler.
        userId = "next-owner";
        generation++;
        home.InvalidatePendingRequests();
        releaseHistory.SetResult();
        await load;
        Check(home.RecentTracks.Count == 0 && !home.HasListeningStats,
            "A successful delayed response cannot repopulate Home after synchronous account invalidation");
    }

    private static HomeViewModel CreateHome(MusifyApiClient api, Func<bool> isSignedIn, Func<string?> currentUserId,
        Func<int> accountGeneration, bool hasRemotePlayback,
        Func<IReadOnlyList<TrackViewModel>, Task>? playedTracks = null,
        Func<CollectionViewModel, Task>? playCollection = null,
        Func<PlaybackContext, PlaybackStart, Task>? startRemote = null) =>
        new(api,
            track => new TrackViewModel(track, _ => Task.CompletedTask, _ => Task.CompletedTask),
            _ => Task.CompletedTask,
            playCollection ?? (_ => Task.CompletedTask),
            playedTracks ?? (_ => Task.CompletedTask),
            startRemote ?? ((_, _) => Task.CompletedTask),
            hasRemotePlayback, isSignedIn, currentUserId, accountGeneration,
            new RelayCommand(() => { }), new RelayCommand(() => { }));

    private static Track TrackOf(int index, string title) => new(
        Guid.Parse($"10000000-0000-0000-0000-{index:000000000000}"), title, "Test artist", "Completed", 180, 0,
        DateTime.UnixEpoch, DateTime.UnixEpoch, "owner", [], false);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }

    private sealed class HomeHandler(IReadOnlyList<Track> history, IReadOnlyList<Mix> mixes) : HttpMessageHandler
    {
        private int _historyRequests;
        public IReadOnlyList<Track>? FirstHistoryTracks { get; init; }
        public TaskCompletionSource? FirstHistoryRequested { get; init; }
        public Task? FirstHistoryGate { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            string body;
            if (path.EndsWith("/listening-history", StringComparison.Ordinal))
            {
                var call = Interlocked.Increment(ref _historyRequests);
                if (call == 1 && FirstHistoryGate is not null)
                {
                    FirstHistoryRequested?.TrySetResult();
                    await FirstHistoryGate.WaitAsync(cancellationToken);
                }
                body = SerializeTracks(call == 1 && FirstHistoryTracks is not null ? FirstHistoryTracks : history);
            }
            else if (path.EndsWith("/listening-stats", StringComparison.Ordinal))
            {
                body = "{\"tracksThisWeek\":3,\"secondsThisWeek\":3660,\"streakDays\":4}";
            }
            else if (path == "/api/mixes")
            {
                body = "[" + string.Join(",", mixes.Select(mix =>
                    $$"""{"id":"{{mix.Id:D}}","title":"{{mix.Title}}","subtitle":"{{mix.Subtitle}}","itemCount":{{mix.ItemCount}},"items":[]}""")) + "]";
            }
            else
            {
                return new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
            }
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }

        private static string SerializeTracks(IEnumerable<Track> tracks) => "[" + string.Join(",", tracks.Select(track =>
            $$"""{"id":"{{track.Id:D}}","title":"{{track.Title}}","artist":"{{track.Artist}}","audioStatus":"{{track.AudioStatus}}","duration":{{track.Duration}},"listensCount":{{track.ListensCount}},"createdAt":"{{track.CreatedAt:O}}","updatedAt":"{{track.UpdatedAt:O}}","ownerUserId":"{{track.OwnerUserId}}","tags":[],"isExplicit":{{track.IsExplicit.ToString().ToLowerInvariant()}}}""")) + "]";
    }

    private sealed class HomeAuthentication : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; } = new("owner", "Owner");
        public bool IsConfigured => true;
        public event EventHandler? CurrentUserChanged { add { } remove { } }
        public Task SignInAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SignOutAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>("test-token");
    }
}
