using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    static class PlayBackSnapshotFactory
    {
        public const double TrackDuration = 123;

        public static Guid TrackId(int number) => Guid.Parse($"ad000000-0000-0000-0000-{number:000000000000}");

        public static Guid EntryId(int number) => Guid.Parse($"ed000000-0000-0000-0000-{number:000000000000}");

        public static PlayBackTrack Track(int number) =>
            new PlayBackTrack(TrackId(number), $"Queued track {number}", "Artist", "owner", TrackDuration);

        public static PlayBackSnapshot Create(long version, IReadOnlyList<int> entries, int? current, Guid? activeDevice,
            bool isPlaying, double positionSeconds, long positionRevision, bool shuffle,
            PlayBackRepeatMode repeat)
        {
            var items = entries
                .Select((number, index) => new PlayBackQueueEntry(
                    EntryId(number),
                    TrackId(number),
                    null,
                    index,
                    PlayBackEntryOrigin.Track))
                .ToArray();

            var currentEntry = current != null ? EntryId(current.Value) : (Guid?)null;
            var context = current != null ? new TrackPlayBackContext(TrackId(current.Value)) : null;
            var state = new PlayBackState(
                items,
                currentEntry,
                context,
                shuffle,
                repeat,
                activeDevice,
                null,
                positionSeconds,
                positionRevision,
                isPlaying);

            return new PlayBackSnapshot(version, state, entries.Select(Track).ToArray());
        }

        public static HttpResponseMessage Respond(PlayBackSnapshot snapshot) =>
            TestResponses.JsonText(
                JsonSerializer.Serialize(snapshot, PlayBackJsonContext.Default.PlayBackSnapshot),
                statusCode: HttpStatusCode.OK);

        public static string OperationType(string? body)
        {
            using var document = JsonDocument.Parse(body!);
            return document.RootElement.GetProperty("operation").GetProperty("type").GetString()!;
        }
    }
}
