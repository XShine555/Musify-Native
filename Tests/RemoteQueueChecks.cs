using System.Net;
using System.Text;
using System.Text.Json;
using Native.Core.Models;
using Native.Core.PlayBack;
using Native.Core.Services;

namespace Native.Tests;

internal static class RemoteQueueChecks
{
    private static readonly Guid EntryId = Guid.Parse("dd2175f7-c6b8-48f0-97ac-a3b78e162176");
    private static readonly Guid TrackId = Guid.Parse("ad2175f7-c6b8-48f0-97ac-a3b78e162176");

    public static async Task RunAsync()
    {
        var authentication = new Authentication();
        var handler = new Handler();
        using var http = new HttpClient(handler);
        await using var client = new RemoteQueueClient(http, new(new Uri("https://musify.test/api/")), authentication);
        handler.Handle = (_, _, _) => Task.FromResult(Response(Snapshot(1)));
        await client.RestoreAsync();
        Check(client.Snapshot?.Version == 1 && !client.OwnsPlayback, "Remote restore does not claim another device's playback");

        var commandBodies = new List<string>();
        var postCount = 0;
        handler.Handle = async (request, _, token) =>
        {
            commandBodies.Add(await request.Content!.ReadAsStringAsync(token));
            if (postCount++ == 0) throw new HttpRequestException("Simulated uncertain delivery.");
            return Response(Snapshot(2, client.DeviceId));
        };
        await client.ExecuteAsync(new StartPlaybackOperation(new TrackPlaybackContext(TrackId), new BeginningPlaybackStart()));
        Check(commandBodies.Count == 2 && commandBodies[0] == commandBodies[1], "Uncertain playback delivery retries the identical command ID and payload");
        using (var document = JsonDocument.Parse(commandBodies[0]))
        {
            var root = document.RootElement;
            Check(root.GetProperty("operation").GetProperty("type").GetString() == "Start" && root.GetProperty("expectedVersion").GetInt64() == 1,
                "Playback commands use the backend polymorphic contract and expected version");
        }

        postCount = 0;
        handler.Handle = (request, _, _) =>
        {
            if (request.Method == HttpMethod.Get) return Task.FromResult(Response(Snapshot(3, client.DeviceId)));
            postCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
        };
        var nextAccepted = await client.ExecuteAsync(new NextPlaybackOperation(EntryId));
        Check(!nextAccepted && postCount == 1 && client.Snapshot?.Version == 3, "Conflicted queue advancement reloads without replaying the mutation");

        postCount = 0;
        handler.Handle = (request, _, _) =>
        {
            if (request.Method == HttpMethod.Get) return Task.FromResult(Response(Snapshot(4, client.DeviceId)));
            return Task.FromResult(postCount++ == 0 ? new HttpResponseMessage(HttpStatusCode.Conflict) : Response(Snapshot(5, client.DeviceId)));
        };
        var seekAccepted = await client.ExecuteAsync(new SeekPlaybackOperation(EntryId, 10));
        Check(seekAccepted && postCount == 2 && client.Snapshot?.Version == 5, "Absolute playback controls retry once against refreshed state");

        postCount = 0;
        commandBodies.Clear();
        handler.Handle = async (request, _, token) =>
        {
            commandBodies.Add(await request.Content!.ReadAsStringAsync(token));
            if (postCount++ == 0) throw new TaskCanceledException("Simulated HTTP timeout without caller cancellation.");
            return Response(Snapshot(6, client.DeviceId));
        };
        var timeoutRecovered = await client.ExecuteAsync(new SetPlayingPlaybackOperation(EntryId, true));
        Check(timeoutRecovered && commandBodies.Count == 2 && commandBodies[0] == commandBodies[1],
            "HTTP timeout recovery preserves command identity");

        authentication.SetUser("second-user");
        handler.Handle = (_, _, _) => Task.FromResult(Response(Snapshot(1)));
        await client.RestoreAsync();
        Check(client.Snapshot?.Version == 1, "Changing account discards the previous account's queue version");

        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        handler.Handle = async (_, _, token) =>
        {
            requestStarted.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
            throw new Exception("The cancelled request unexpectedly resumed.");
        };
        var reload = client.ReloadAsync();
        await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        authentication.SetUser(null);
        try
        {
            await reload.WaitAsync(TimeSpan.FromSeconds(3));
            throw new Exception("An old-account queue request unexpectedly succeeded.");
        }
        catch (OperationCanceledException)
        {
            Check(client.Snapshot is null, "Sign-out cancels old-account queue requests and clears private snapshots");
        }
    }

    private static PlaybackSnapshot Snapshot(long version, Guid? deviceId = null) => new(version,
        new PlaybackState([new(EntryId, TrackId, null, 0, PlaybackEntryOrigin.Track)], EntryId,
            new TrackPlaybackContext(TrackId), false, PlaybackRepeatMode.Off, deviceId ?? Guid.Empty,
            null, 0, 0, false), [new(TrackId, "Test song", "Artist", "owner", 123)]);

    private static HttpResponseMessage Response(PlaybackSnapshot snapshot) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(snapshot, PlaybackJsonContext.Default.PlaybackSnapshot), Encoding.UTF8, "application/json")
    };

    private static void Check(bool result, string message)
    {
        if (!result) throw new Exception("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }

    private sealed class Handler : HttpMessageHandler
    {
        private int _requestCount;
        public Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> Handle { private get; set; } =
            (_, _, _) => throw new InvalidOperationException("Configure the test response before sending a request.");
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Handle(request, ++_requestCount, cancellationToken);
    }

    private sealed class Authentication : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; private set; } = new("first-user", "User");
        public bool IsConfigured => true;
        public event EventHandler? CurrentUserChanged;
        public void SetUser(string? userId) { CurrentUser = userId is null ? null : new(userId, "User"); CurrentUserChanged?.Invoke(this, EventArgs.Empty); }
        public Task SignInAsync(CancellationToken cancellationToken = default) { SetUser("first-user"); return Task.CompletedTask; }
        public Task SignOutAsync(CancellationToken cancellationToken = default) { SetUser(null); return Task.CompletedTask; }
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(CurrentUser?.Id);
    }
}
