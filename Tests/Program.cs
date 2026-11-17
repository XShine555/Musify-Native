using System.Net;
using System.Text;
using Native.Tests;
using Native.Core.Services;
using Native.Core.Api;
using Native.Core.PlayBack;

var trackId = Guid.Parse("ad2175f7-c6b8-48f0-97ac-a3b78e162176");
Native.Tests.NavigationChecks.Run();
await Native.Tests.ProfileViewModelChecks.RunAsync();
await Native.Tests.HomeViewModelChecks.RunAsync();
await Native.Tests.SessionStateChecks.RunAsync();
await Native.Tests.LibraryStoreChecks.RunAsync();
await Native.Tests.LibraryWriteChecks.RunAsync();
Native.Tests.AuthConfigChecks.Run();
await Native.Tests.AuthRedirectChecks.RunAsync();
await Native.Tests.SessionStoreChecks.RunAsync();
var handler = new RecordingHandler();
using var http = new HttpClient(handler);
var api = new MusifyApiClient(http, new(new Uri("https://musify.test/api/")), new TokenProvider());
handler.Response = """
{"items":[{"track":{"id":"ad2175f7-c6b8-48f0-97ac-a3b78e162176","title":"Test song","artist":"Artist","audioStatus":"Completed","duration":123,"listensCount":1,"createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z","ownerUserId":"owner","tags":[],"isExplicit":false}}],"pageNumber":2,"pageSize":50,"pageCount":2,"totalItemCount":51,"hasPreviousPage":true,"hasNextPage":false}
""";
var page = await api.Tracks.SearchTracksAsync("a & b", pageNumber: 2);
Assert(page.Items.Single().Id == trackId && page.PageNumber == 2, "Search wrapper deserialization");
Assert(handler.Address!.AbsolutePath == "/api/tracks" && handler.Address.Query.Contains("name=a%20%26%20b"), "Search URL encoding and base path");
Assert(handler.Authorization == "Bearer test-token", "Optional-auth catalog request carries session");

handler.Response = "true";
await api.Listening.ToggleLikeAsync(trackId);
Assert(handler.Method == HttpMethod.Post && handler.Body == $"{{\"trackId\":\"{trackId}\"}}", "Like JSON contract");

var playlistId = Guid.Parse("10000000-0000-0000-0000-000000000002");
handler.Response = "{\"addedCount\":3}";
var addedCount = await api.Playlists.AddAlbumToPlaylistAsync(playlistId, trackId);
Assert(addedCount == 3 && handler.Method == HttpMethod.Post && handler.Body is null &&
       handler.Address!.AbsolutePath == $"/api/playlists/{playlistId:D}/albums/{trackId:D}" &&
       handler.Authorization == "Bearer test-token", "Album playlist endpoint, empty body, authentication and response contract");

handler.Response = """
{"id":"ad2175f7-c6b8-48f0-97ac-a3b78e162176","name":"Coverless playlist","visibility":"Private","createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z","coverTrackIds":[]}
""";
await api.Playlists.CreatePlaylistAsync(new("Coverless playlist", null, "Private", null));
using (var request = System.Text.Json.JsonDocument.Parse(handler.Body!))
{
    Assert(request.RootElement.GetProperty("pictureIntentId").ValueKind == System.Text.Json.JsonValueKind.Null,
        "Playlist creation supports the API's optional cover");
}

handler.Response = """
{"manifestUrl":"https://media.test/audio/index.m3u8","ticket":"signed-ticket","expiresInSeconds":60,"listenId":null,"previewDurationSeconds":30}
""";
var stream = await api.Tracks.GetTrackStreamAsync(trackId);
Assert(stream.PreviewDurationSeconds == 30 && stream.ManifestUrl.Scheme == "https", "Playback stream contract");

using var anonymousHttp = new HttpClient(handler);
var anonymous = new MusifyApiClient(anonymousHttp, new(new Uri("https://musify.test/api/")));
var requestsBefore = handler.RequestCount;
try
{
    await anonymous.Listening.ToggleLikeAsync(trackId);
    throw new Exception("Anonymous mutation unexpectedly succeeded.");
}
catch (InvalidOperationException)
{
    Assert(handler.RequestCount == requestsBefore, "Anonymous mutation rejected before HTTP");
}

handler.Status = HttpStatusCode.Forbidden;
handler.Response = "private upstream diagnostic";
try
{
    await api.Tracks.SearchTracksAsync(null);
    throw new Exception("Forbidden response unexpectedly succeeded.");
}
catch (MusifyApiException error)
{
    Assert(!error.Message.Contains("private upstream diagnostic"), "Upstream diagnostics are not exposed");
}
double clockSeconds = 0;
double reportedSeconds = 0;
var tracker = new ListenTracker((_, seconds) =>
{
    reportedSeconds = seconds;
    return Task.CompletedTask;
}, elapsedSeconds: () => clockSeconds);
tracker.Begin(trackId);
tracker.Observe(new(true, 0, 300));
clockSeconds = 1;
tracker.Observe(new(true, 1, 300));
tracker.Interrupt();
clockSeconds = 2;
tracker.Observe(new(true, 200, 300));
clockSeconds = 3;
tracker.Observe(new(false, 201, 300));
clockSeconds = 4;
tracker.Observe(new(true, 201, 300));
clockSeconds = 5;
tracker.Observe(new(true, 202, 300));
await tracker.FlushAsync();
Assert(reportedSeconds == 2, "Listening progress excludes seeks and paused time");

handler.Status = HttpStatusCode.OK;
handler.Response = """
{"manifestUrl":"file:///private/audio","ticket":"signed-ticket","expiresInSeconds":60}
""";
try
{
    await api.Tracks.GetTrackStreamAsync(trackId);
    throw new Exception("Invalid stream URL unexpectedly succeeded.");
}
catch (InvalidDataException)
{
    Console.WriteLine("PASS: Invalid media URL rejected.");
}
Console.WriteLine("PASS: Native contract, authorization and listening checks.");
await Native.Tests.RemoteQueueChecks.RunAsync();
await Native.Tests.WorkflowChecks.RunAsync();
await Native.Tests.UploadBatchChecks.RunAsync();
await Native.Tests.RemotePlaybackChecks.RunAsync();

static void Assert(bool condition, string name)
{
    if (!condition) throw new Exception("Failed: " + name);
    Console.WriteLine("PASS: " + name);
}
