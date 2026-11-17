using System.Net;
using System.Text;
using System.Text.Json;
using Native.Core.Models;
using Native.Core.PlayBack;
using Native.Core.Services;
using Native.Core.Api;
using Native.Core.ViewModels;

namespace Native.Tests;

internal static class RemotePlaybackChecks
{
    private static readonly Guid EntryId = Guid.Parse("ed2175f7-c6b8-48f0-97ac-a3b78e162176");
    private static readonly Guid TrackId = Guid.Parse("ad2175f7-c6b8-48f0-97ac-a3b78e162176");

    public static async Task RunAsync()
    {
        var auth = new Auth();
        var handler = new Backend();
        using var http = new HttpClient(handler);
        var options = new MusifyApiOptions(new Uri("https://musify.test/api/"));
        var api = new MusifyApiClient(http, options, auth);
        var remote = new RemoteQueueClient(http, options, auth);
        var audio = new Audio();
        await using var host = new MusifyTestComposition(api, audio, auth, remote);
        var viewModel = host.ViewModel;
        await viewModel.InitializeAsync();
        Check(!viewModel.HasError, "Remote playback initializes with the catalog: " + viewModel.ErrorMessage);
        Check(viewModel.Player.CurrentTrack?.Id == TrackId && audio.PlayCalls == 0,
            "Restoring a shared queue displays its track without starting audio");
        Check(viewModel.Player.TakeOverPlaybackCommand.CanExecute(null) && !viewModel.Player.PlayPauseCommand.CanExecute(null),
            "A different active device requires explicit playback takeover");
        await viewModel.Player.SeekAsync(90);
        Check(handler.SeekRequests == 0 && audio.SeekCalls == 0, "Seeking cannot change another device's playback");

        await viewModel.Player.TakeOverPlaybackCommand.ExecuteAsync();
        Check(remote.OwnsPlayback && !viewModel.Player.IsPlaying, "Taking over a paused session preserves its paused state");
        Check(audio.PlayCalls == 0, "Taking over a paused session never briefly starts native audio");
        await viewModel.Player.SeekAsync(34);
        Check(handler.SeekRequests == 1 && remote.Snapshot?.State.PositionSeconds == 34 && viewModel.Player.PositionSeconds == 34,
            "Owned seeking updates the authoritative queue and the visible position");
        await viewModel.Player.PlayPauseCommand.ExecuteAsync();
        Check(viewModel.Player.IsPlaying && audio.PlayCalls > 0, "A paused restored session starts real audio when Play is requested");
        await auth.SignOutAsync();
        Check(viewModel.Player.CurrentTrack is null && viewModel.Queue.Items.Count == 0 && audio.StopCalls > 0,
            "Signing out cancels remote playback and clears the visible queue");
    }

    private static void Check(bool result, string message)
    {
        if (!result) throw new Exception("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }

    private sealed class Backend : HttpMessageHandler
    {
        public int SeekRequests { get; private set; }
        private PlaybackSnapshot _snapshot = new(1, new PlaybackState(
            [new(EntryId, TrackId, null, 0, PlaybackEntryOrigin.Track)], EntryId, new TrackPlaybackContext(TrackId), false,
            PlaybackRepeatMode.Off, Guid.Parse("fd2175f7-c6b8-48f0-97ac-a3b78e162176"), null, 12, 0, false),
            [new(TrackId, "A real queue item", "Artist", "owner", 123)]);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/PlayBack/Queue") && request.Method == HttpMethod.Get) return QueueResponse();
            if (path.Contains("/PlayBack/Queue/"))
            {
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                var root = body.RootElement;
                var operation = root.GetProperty("operation");
                var type = operation.GetProperty("type").GetString();
                var deviceId = root.GetProperty("deviceId").GetGuid();
                var state = _snapshot.State;
                if (type == "Seek")
                {
                    SeekRequests++;
                    Check(operation.GetProperty("expectedEntryId").GetGuid() == EntryId, "Seeking is bound to the current queue entry");
                }
                state = type switch
                {
                    "TakeOver" => state with { ActiveDeviceId = deviceId },
                    "SetPlaying" => state with { IsPlaying = operation.GetProperty("isPlaying").GetBoolean() },
                    "Seek" => state with { PositionSeconds = operation.GetProperty("positionSeconds").GetDouble(), PositionRevision = state.PositionRevision + 1 },
                    "Checkpoint" => state with { PositionSeconds = operation.GetProperty("positionSeconds").GetDouble(), IsPlaying = operation.GetProperty("isPlaying").GetBoolean() },
                    _ => throw new Exception("Unexpected playback operation: " + type)
                };
                _snapshot = _snapshot with { Version = _snapshot.Version + 1, State = state };
                return type == "Checkpoint" ? new HttpResponseMessage(HttpStatusCode.NoContent) : QueueResponse();
            }
            if (path.EndsWith("/stream")) return Json("{\"manifestUrl\":\"https://media.test/manifest.m3u8\",\"ticket\":\"test-ticket\",\"expiresInSeconds\":60}");
            if (path is "/api/mixes" or "/api/genres" || path.EndsWith("/listening-history")) return Json("[]");
            if (path.EndsWith("/listening-stats")) return Json("{\"tracksThisWeek\":0,\"secondsThisWeek\":0,\"streakDays\":0}");
            return Json("{\"items\":[],\"pageNumber\":1,\"pageSize\":50,\"pageCount\":0,\"totalItemCount\":0,\"hasPreviousPage\":false,\"hasNextPage\":false}");
        }

        private HttpResponseMessage QueueResponse() => Json(JsonSerializer.Serialize(_snapshot, PlaybackJsonContext.Default.PlaybackSnapshot));
        private static HttpResponseMessage Json(string value) => new(HttpStatusCode.OK) { Content = new StringContent(value, Encoding.UTF8, "application/json") };
    }

    private sealed class Auth : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; private set; } = new("owner", "Owner");
        public bool IsConfigured => true;
        public event EventHandler? CurrentUserChanged;
        public Task SignInAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SignOutAsync(CancellationToken cancellationToken = default) { CurrentUser = null; CurrentUserChanged?.Invoke(this, EventArgs.Empty); return Task.CompletedTask; }
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(CurrentUser is null ? null : "test-token");
    }

    private sealed class Audio : IMediaPlayback
    {
        public int PlayCalls { get; private set; }
        public int StopCalls { get; private set; }
        public int SeekCalls { get; private set; }
        public event Action<MediaPlaybackState>? StateChanged;
        public event Action? Ended { add { } remove { } }
        public Task PlayAsync(Uri uri, double? previewDurationSeconds = null, CancellationToken cancellationToken = default)
        {
            PlayCalls++;
            StateChanged?.Invoke(new(true, 0, 123));
            return Task.CompletedTask;
        }
        public void Pause() => StateChanged?.Invoke(new(false, 12, 123));
        public void Resume() => StateChanged?.Invoke(new(true, 12, 123));
        public void Stop() { StopCalls++; StateChanged?.Invoke(new(false, 0, 0)); }
        public void Seek(double positionSeconds) { SeekCalls++; }
        public void SetVolume(double volume) { }
        public void Dispose() { }
    }
}
