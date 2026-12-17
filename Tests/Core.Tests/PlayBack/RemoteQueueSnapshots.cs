using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    static class RemoteQueueSnapshots
    {
        public static readonly Guid EntryId = Guid.Parse("dd2175f7-c6b8-48f0-97ac-a3b78e162176");

        public static readonly Guid TrackId = Guid.Parse("ad2175f7-c6b8-48f0-97ac-a3b78e162176");

        public static PlayBackSnapshot Create(long version, Guid? deviceId) => new PlayBackSnapshot(
            version,
            new PlayBackState(
                [new PlayBackQueueEntry(EntryId, TrackId, null, 0, PlayBackEntryOrigin.Track)],
                EntryId,
                new TrackPlayBackContext(TrackId),
                false,
                PlayBackRepeatMode.Off,
                deviceId ?? Guid.Empty,
                null,
                0,
                0,
                false),
            [new PlayBackTrack(TrackId, "Test song", "Artist", "owner", 123)]);

        public static HttpResponseMessage Respond(PlayBackSnapshot snapshot) =>
            TestResponses.JsonText(
                JsonSerializer.Serialize(snapshot, PlayBackJsonContext.Default.PlayBackSnapshot),
                statusCode: HttpStatusCode.OK);
    }
}
