using System.Text;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Home;
using Native.Core.Models;
using Native.Core.PlayBack;
using Native.Core.Services;
using Native.Core.Api;
using Native.Core.State;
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
        using var session = new SessionState(new HomeAuthentication());
        IReadOnlyList<TrackViewModel>? locallyPlayed = null;
        CollectionViewModel? playedMix = null;
        PlaybackContext? remoteContext = null;
        var localHome = CreateHome(api, session, false,
            playedTracks: played => { locallyPlayed = played; return Task.CompletedTask; },
            playCollection: collection => { playedMix = collection; return Task.CompletedTask; });

        using var localLease = session.Capture(requireSignedIn: true);
        var request = localHome.BeginLoad(localLease);
        Check(await localHome.LoadMixesAsync(request, localLease) is null, "Home loads mixes without error");
        var errors = await localHome.LoadListeningDataAsync(request, localLease);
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

        var remoteHome = CreateHome(api, session, true,
            startRemote: (context, _) => { remoteContext = context; return Task.CompletedTask; });
        var remoteRequest = remoteHome.BeginLoad(localLease);
        await remoteHome.LoadListeningDataAsync(remoteRequest, localLease);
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
        var authentication = new HomeAuthentication();
        using var session = new SessionState(authentication);
        var api = new MusifyApiClient(http, new(new Uri("https://musify.test/api/")), authentication);
        var home = CreateHome(api, session, false);
        using var lease = session.Capture(requireSignedIn: true);
        var older = home.BeginLoad(lease);
        var olderTask = home.LoadListeningDataAsync(older, lease);
        await firstHistory.Task.WaitAsync(TimeSpan.FromSeconds(3));

        var latest = home.BeginLoad(lease);
        await home.LoadListeningDataAsync(latest, lease);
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
        var authentication = new HomeAuthentication();
        using var session = new SessionState(authentication);
        var api = new MusifyApiClient(http, new(new Uri("https://musify.test/api/")), authentication);
        var home = CreateHome(api, session, false);
        session.Changed += _ => home.InvalidatePendingRequests();
        using var lease = session.Capture(requireSignedIn: true);
        var request = home.BeginLoad(lease);
        var load = home.LoadListeningDataAsync(request, lease);
        await historyRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));

        // The root increments this generation and invalidates Home before posting its UI-dispatched account handler.
        authentication.SetUser(new AuthenticatedUser("next-owner", "Next owner"));
        releaseHistory.SetResult();
        try { await load; }
        catch (OperationCanceledException) when (lease.Token.IsCancellationRequested) { }
        Check(home.RecentTracks.Count == 0 && !home.HasListeningStats,
            "A successful delayed response cannot repopulate Home after synchronous account invalidation");
    }

    private static HomeViewModel CreateHome(MusifyApiClient api, SessionState session, bool hasRemotePlayback,
        Func<IReadOnlyList<TrackViewModel>, Task>? playedTracks = null,
        Func<CollectionViewModel, Task>? playCollection = null,
        Func<PlaybackContext, PlaybackStart, Task>? startRemote = null) =>
        new(api,
            track => new TrackViewModel(track, _ => Task.CompletedTask, _ => Task.CompletedTask),
            _ => Task.CompletedTask,
            playCollection ?? (_ => Task.CompletedTask),
            playedTracks ?? (_ => Task.CompletedTask),
            startRemote ?? ((_, _) => Task.CompletedTask),
            hasRemotePlayback, session,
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
        public AuthenticatedUser? CurrentUser { get; private set; } = new("owner", "Owner");
        public bool IsConfigured => true;
        public event EventHandler? CurrentUserChanged;
        public void SetUser(AuthenticatedUser? user)
        {
            CurrentUser = user;
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }
        public Task SignInAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SignOutAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>("test-token");
    }
}
