using System.Net;
using System.Text;
using System.Text.Json;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.PlayBack;

namespace Musify.Native.Core.Tests.PlayBack
{
    sealed class RemotePlaybackBackend : HttpMessageHandler
    {
        public static readonly Guid EntryId = Guid.Parse("ed2175f7-c6b8-48f0-97ac-a3b78e162176");

        public static readonly Guid TrackId = Guid.Parse("ad2175f7-c6b8-48f0-97ac-a3b78e162176");

        PlaybackSnapshot _snapshot = new PlaybackSnapshot(
            1,
            new PlaybackState(
                [new PlaybackQueueEntry(EntryId, TrackId, null, 0, PlaybackEntryOrigin.Track)],
                EntryId,
                new TrackPlaybackContext(TrackId),
                false,
                PlaybackRepeatMode.Off,
                Guid.Parse("fd2175f7-c6b8-48f0-97ac-a3b78e162176"),
                null,
                12,
                0,
                false),
            [new PlaybackTrack(TrackId, "A real queue item", "Artist", "owner", 123)]);

        public int SeekRequests { get; private set; }

        public int SeekEntryMismatches { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/playback/queue", StringComparison.Ordinal) && request.Method == HttpMethod.Get)
                return QueueResponse();
            if (path.Contains("/playback/queue/", StringComparison.Ordinal))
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
                    if (operation.GetProperty("expectedEntryId").GetGuid() != EntryId)
                        SeekEntryMismatches++;
                }

                state = type switch
                {
                    "TakeOver" => state with { ActiveDeviceId = deviceId },
                    "SetPlaying" => state with { IsPlaying = operation.GetProperty("isPlaying").GetBoolean() },
                    "Seek" => state with
                    {
                        PositionSeconds = operation.GetProperty("positionSeconds").GetDouble(),
                        PositionRevision = state.PositionRevision + 1
                    },
                    "Checkpoint" => state with
                    {
                        PositionSeconds = operation.GetProperty("positionSeconds").GetDouble(),
                        IsPlaying = operation.GetProperty("isPlaying").GetBoolean()
                    },
                    _ => throw new InvalidOperationException("Unexpected playback operation: " + type)
                };

                _snapshot = _snapshot with { Version = _snapshot.Version + 1, State = state };
                return type == "Checkpoint" ? new HttpResponseMessage(HttpStatusCode.NoContent) : QueueResponse();
            }

            if (path.EndsWith("/stream", StringComparison.Ordinal))
                return Json("{\"manifestUrl\":\"https://media.test/manifest.m3u8\",\"ticket\":\"test-ticket\",\"expiresInSeconds\":60}");
            if (path == "/api/mixes" || path == "/api/genres" || path.EndsWith("/listening-history", StringComparison.Ordinal))
                return Json("[]");
            if (path.EndsWith("/listening-stats", StringComparison.Ordinal))
                return Json("{\"tracksThisWeek\":0,\"secondsThisWeek\":0,\"streakDays\":0}");

            return Json("{\"items\":[],\"pageNumber\":1,\"pageSize\":50,\"pageCount\":0,\"totalItemCount\":0,\"hasPreviousPage\":false,\"hasNextPage\":false}");
        }

        HttpResponseMessage QueueResponse() =>
            Json(JsonSerializer.Serialize(_snapshot, PlaybackJsonContext.Default.PlaybackSnapshot));

        static HttpResponseMessage Json(string value) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(value, Encoding.UTF8, "application/json")
        };
    }
}
