using System.Net;
using System.Text;
using Native.Core.Models;
using Native.Core.PlayBack;
using Native.Core.Services;
using Native.Core.Api;
using Native.Core.ViewModels;

namespace Native.Tests;

internal static class WorkflowChecks
{
    private const string TrackJson = """
{"id":"ad2175f7-c6b8-48f0-97ac-a3b78e162176","title":"Owned song","artist":"Artist","audioStatus":"Completed","duration":123,"listensCount":1,"createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z","ownerUserId":"owner","tags":[],"isExplicit":false}
""";
    private static string TrackPage => Page(TrackJson);
    private static string SearchPage => Page("{\"track\":" + TrackJson + "}");

    public static async Task RunAsync()
    {
        var handler = new RoutingHandler();
        using var http = new HttpClient(handler);
        var auth = new TestAuthentication();
        var audio = new TestPlayback();
        var api = new MusifyApiClient(http, new(new Uri("https://musify.test/api/")), auth);
        var navigation = new NavigationService();
        await using var host = new MusifyTestComposition(api, audio, auth, navigation: navigation);
        var viewModel = host.ViewModel;
        await viewModel.InitializeAsync();
        Check(!viewModel.HasError, "Signed-in initialization completes: " + viewModel.ErrorMessage);
        Check(viewModel.Library.Playlists.Single().TrackCount == 1, "Playlist summaries use the API's authoritative song count");
        Check(viewModel.Home.HomePlaylists.Single().TrackCount == 1, "Home playlist cards reuse their loaded playlist song count");
        Check(viewModel.Library.MyTracks.Count == 1 && viewModel.Library.MyTracks[0].Track.OwnerUserId == "owner", "Management excludes coauthored tracks owned by another user");

        viewModel.Library.Editor.CreateAlbumCommand.Execute(null);
        viewModel.Library.Editor.CancelEditorCommand.Execute(null);
        Check(navigation.CurrentRoute == NativeRoute.Albums, "Cancelling album creation returns to the albums page");
        viewModel.Library.Editor.CreatePlaylistCommand.Execute(null);
        viewModel.Library.Editor.CancelEditorCommand.Execute(null);
        Check(navigation.CurrentRoute == NativeRoute.Library, "Cancelling playlist creation still returns to the library");

        Check(StatusLabel("Pending") == "Queued" && StatusLabel("Processing") == "Processing" &&
              StatusLabel("Completed") == "Processed" && StatusLabel("Failed") == "Errors",
            "Track processing labels preserve every API status enum");

        handler.FailAlbumLibrary = true;
        await viewModel.InitializeAsync();
        Check(viewModel.HasError && viewModel.Library.MyTracks.Count == 1 && viewModel.Library.Playlists.Count == 1 && viewModel.Library.FavoriteTracks.Count == 1,
            "One failed library endpoint does not block other signed-in collections");
        handler.FailAlbumLibrary = false;
        await viewModel.InitializeAsync();
        Check(!viewModel.HasError, "A successful library retry clears partial-load failures");

        var ownedTrack = viewModel.Library.MyTracks[0];
        ownedTrack.IsAlbumTrackSelected = true;
        var ownedTrackCollectionChanges = 0;
        viewModel.Library.MyTracks.CollectionChanged += (_, _) => ownedTrackCollectionChanges++;
        await viewModel.ExploreTracks[0].ToggleLikeCommand.ExecuteAsync();
        Check(ownedTrackCollectionChanges == 0 && viewModel.Library.MyTracks[0].IsAlbumTrackSelected,
            "Like-only library snapshots preserve owned-track row identity and album selection without collection resets");
        Check(viewModel.ExploreTracks[0].IsLiked && viewModel.Home.RecentTracks[0].IsLiked && viewModel.Library.MyTracks[0].IsLiked && viewModel.Search.Tracks[0].IsLiked,
            "Favorite state stays consistent across independent rows");
        Check(viewModel.Library.FavoriteTracks.Count == 1, "Favorite result uses backend state");

        handler.RejectNextSearch = true;
        await viewModel.Search.SearchAsync();
        Check(viewModel.HasError, "A rejected search surfaces its failure");
        await viewModel.Search.SearchAsync();
        Check(!viewModel.HasError, "A successful retry clears the previous search failure");

        using var uploadAudio = new MemoryStream([1, 2, 3]);
        using var uploadCover = new MemoryStream([4, 5, 6]);
        var uploading = viewModel.Library.UploadTrackAsync(new TrackUploadRequest("Pending upload", ["Pop"], false,
            "png", "image/png", 3, uploadCover, "mp3", "audio/mpeg", 3, uploadAudio), navigateToMusic: false);
        await handler.UploadRequested.Task;
        await viewModel.SignOutAsync();
        await uploading.WaitAsync(TimeSpan.FromSeconds(3));
        Check(handler.UploadWasCancelled && viewModel.Library.MyTracks.Count == 0, "Sign-out cancels a pending upload before it can create a track");
        auth.SetUser(new("owner", "Owner"));
        await viewModel.InitializeAsync();

        var delayedStream = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        handler.StreamDelay = delayedStream.Task;
        var playTask = viewModel.ExploreTracks[0].PlayCommand.ExecuteAsync();
        await handler.StreamRequested.Task;
        await viewModel.SignOutAsync();
        delayedStream.SetResult();
        await playTask;
        Check(audio.PlayCalls == 0, "Sign-out prevents pending streams from restarting playback");
        Check(viewModel.Library.MyTracks.Count == 0 && viewModel.Library.FavoriteTracks.Count == 0 && viewModel.Queue.Items.Count == 0 && viewModel.Player.CurrentTrack is null,
            "Sign-out clears private music and playback state");

        auth.SetUser(new("owner", "Owner"));
        var delayedLibrary = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        handler.LibraryDelay = delayedLibrary.Task;
        var refreshTask = viewModel.InitializeAsync();
        await handler.LibraryRequested.Task;
        await viewModel.SignOutAsync();
        delayedLibrary.SetResult();
        await refreshTask;
        Check(viewModel.Library.MyTracks.Count == 0 && viewModel.Library.Playlists.Count == 0,
            "Private responses arriving after sign-out cannot repopulate the library");

        handler.PlaylistDetailDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        auth.SetUser(new("owner", "Owner"));
        var playlistRefreshTask = viewModel.InitializeAsync();
        await handler.PlaylistDetailRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await viewModel.SignOutAsync();
        handler.PlaylistDetailDelay.SetResult();
        await playlistRefreshTask;
        Check(viewModel.Library.MyTracks.Count == 0 && viewModel.Library.Playlists.Count == 0 && viewModel.Library.Albums.Count == 0,
            "A delayed playlist detail response cannot repopulate private data after sign-out");
        await viewModel.DisposeAsync();

        var accountAuth = new TestAuthentication();
        var delayedHistory = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var accountHandler = new RoutingHandler { ListeningHistoryDelay = delayedHistory.Task };
        using var accountHttp = new HttpClient(accountHandler);
        var accountApi = new MusifyApiClient(accountHttp, new(new Uri("https://musify.test/api/")), accountAuth);
        var queuedDispatcher = new QueuedDispatcher();
        await using var accountHost = new MusifyTestComposition(accountApi, new TestPlayback(), accountAuth, dispatcher: queuedDispatcher);
        var accountViewModel = accountHost.ViewModel;
        var accountLoad = accountViewModel.InitializeAsync();
        await accountHandler.ListeningHistoryRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
        accountAuth.SetUser(new("next-owner", "Next Owner"));
        delayedHistory.SetResult();
        await accountLoad;
        Check(accountViewModel.Home.RecentTracks.Count == 0 && queuedDispatcher.PendingCount > 0,
            "Account change invalidates a successful Home response before its UI-dispatched handler runs");
    }

    private static string Page(string items) => "{\"items\":[" + items + "],\"pageNumber\":1,\"pageSize\":50,\"pageCount\":1,\"totalItemCount\":1,\"hasPreviousPage\":false,\"hasNextPage\":false}";

    private static void Check(bool result, string message)
    {
        if (!result) throw new Exception("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }

    private static string StatusLabel(string status)
    {
        var track = new Track(Guid.NewGuid(), "Status test", null, status, 0, 0,
            DateTime.UnixEpoch, DateTime.UnixEpoch, "owner", [], false);
        return new TrackViewModel(track, _ => Task.CompletedTask, _ => Task.CompletedTask).AudioStatusText;
    }

    private sealed class RoutingHandler : HttpMessageHandler
    {
        public Task? StreamDelay { get; set; }
        public Task? LibraryDelay { get; set; }
        public TaskCompletionSource? PlaylistDetailDelay { get; set; }
        public bool RejectNextSearch { get; set; }
        public bool FailAlbumLibrary { get; set; }
        public TaskCompletionSource StreamRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource LibraryRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource PlaylistDetailRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ListeningHistoryRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task? ListeningHistoryDelay { get; set; }
        public TaskCompletionSource UploadRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool UploadWasCancelled { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/tracks/upload-urls")
            {
                UploadRequested.TrySetResult();
                try { await Task.Delay(Timeout.Infinite, cancellationToken); }
                catch (OperationCanceledException) { UploadWasCancelled = true; throw; }
            }
            if (path == "/api/tracks" && RejectNextSearch)
            {
                RejectNextSearch = false;
                return new HttpResponseMessage(HttpStatusCode.BadRequest);
            }
            if (path == "/api/albums/users/owner" && FailAlbumLibrary)
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            if (path == "/api/users/owner/listening-history" && ListeningHistoryDelay is not null)
            {
                ListeningHistoryRequested.TrySetResult();
                await ListeningHistoryDelay.WaitAsync(cancellationToken);
            }
            string content;
            if (path.EndsWith("/stream"))
            {
                StreamRequested.TrySetResult();
                if (StreamDelay is not null) await StreamDelay.WaitAsync(cancellationToken);
                content = "{\"manifestUrl\":\"https://media.test/manifest.m3u8\",\"ticket\":\"test-ticket\",\"expiresInSeconds\":60}";
            }
            else if (path == "/api/tracks/users/owner")
            {
                if (LibraryDelay is not null)
                {
                    LibraryRequested.TrySetResult();
                    await LibraryDelay.WaitAsync(cancellationToken);
                }
                content = Page(TrackJson + "," + TrackJson.Replace("ad2175f7-c6b8-48f0-97ac-a3b78e162176", "bd2175f7-c6b8-48f0-97ac-a3b78e162176").Replace("\"ownerUserId\":\"owner\"", "\"ownerUserId\":\"someone-else\""));
            }
            else
            {
                content = path switch
                {
                    "/api/tracks" => SearchPage,
                    "/api/likes" => Page(FailAlbumLibrary ? TrackJson : string.Empty),
                    "/api/playlists/users/owner" => Page("{\"id\":\"11111111-1111-1111-1111-111111111111\",\"name\":\"My playlist\",\"visibility\":\"Private\",\"createdAt\":\"2026-01-01T00:00:00Z\",\"updatedAt\":\"2026-01-01T00:00:00Z\",\"coverTrackIds\":[]}"),
                    "/api/playlists/11111111-1111-1111-1111-111111111111/tracks" => await GetPlaylistTracksAsync(cancellationToken),
                    "/api/likes/toggle" => "true",
                    "/api/users/owner/listening-history" => "[" + TrackJson + "]",
                    "/api/users/owner/listening-stats" => "{\"tracksThisWeek\":1,\"secondsThisWeek\":60,\"streakDays\":1}",
                    "/api/genres" or "/api/genres/available" or "/api/mixes" => "[]",
                    _ => Page(string.Empty)
                };
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
        }

        private async Task<string> GetPlaylistTracksAsync(CancellationToken cancellationToken)
        {
            if (PlaylistDetailDelay is { } delay)
            {
                PlaylistDetailRequested.TrySetResult();
                await delay.Task.WaitAsync(cancellationToken);
            }

            return Page(TrackJson);
        }
    }

    private sealed class TestAuthentication : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; private set; } = new("owner", "Owner");
        public bool IsConfigured => true;
        public event EventHandler? CurrentUserChanged;
        public void SetUser(AuthenticatedUser? user, bool notify = true)
        {
            CurrentUser = user;
            if (notify) CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }
        public Task SignInAsync(CancellationToken cancellationToken = default) { SetUser(new("owner", "Owner")); return Task.CompletedTask; }
        public Task SignOutAsync(CancellationToken cancellationToken = default) { SetUser(null); return Task.CompletedTask; }
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(CurrentUser is null ? null : "test-token");
    }

    private sealed class QueuedDispatcher : IUiDispatcher
    {
        private readonly Queue<Action> _pending = new();
        public int PendingCount => _pending.Count;
        public void Post(Action action) => _pending.Enqueue(action);
    }

    private sealed class TestPlayback : IMediaPlayback
    {
        public int PlayCalls { get; private set; }
        public event Action<MediaPlaybackState>? StateChanged;
        public event Action? Ended { add { } remove { } }
        public Task PlayAsync(Uri streamUri, double? previewDurationSeconds = null, CancellationToken cancellationToken = default)
        {
            PlayCalls++;
            StateChanged?.Invoke(new(true, 0, 123));
            return Task.CompletedTask;
        }
        public void Stop() => StateChanged?.Invoke(new(false, 0, 0));
        public void Pause() => StateChanged?.Invoke(new(false, 1, 123));
        public void Resume() => StateChanged?.Invoke(new(true, 1, 123));
        public void Seek(double seconds) { }
        public void SetVolume(double volume) { }
        public void Dispose() { }
    }
}




