using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Models.Playback.Contexts;
using Musify.Native.Core.Playback;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Playback
{
    static class RemoteQueueSnapshots
    {
        public static readonly Guid EntryId = Guid.Parse("dd2175f7-c6b8-48f0-97ac-a3b78e162176");

        public static readonly Guid TrackId = Guid.Parse("ad2175f7-c6b8-48f0-97ac-a3b78e162176");

        public static PlaybackSnapshot Create(long version, Guid? deviceId) => new PlaybackSnapshot(
            version,
            new PlaybackState(
                [new PlaybackQueueEntry(EntryId, TrackId, null, 0, PlaybackEntryOrigin.Track)],
                EntryId,
                new TrackPlaybackContext(TrackId),
                false,
                PlaybackRepeatMode.Off,
                deviceId ?? Guid.Empty,
                null,
                0,
                0,
                false),
            [new PlaybackTrack(TrackId, "Test song", "Artist", "owner", 123)]);

        public static HttpResponseMessage Respond(PlaybackSnapshot snapshot) =>
            TestResponses.JsonText(
                JsonSerializer.Serialize(snapshot, PlaybackJsonContext.Default.PlaybackSnapshot),
                statusCode: HttpStatusCode.OK);
    }
}
