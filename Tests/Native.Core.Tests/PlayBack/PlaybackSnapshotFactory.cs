using System.Net;
using System.Text.Json;
using Native.Core.Models.PlayBack;
using Native.Core.Models.PlayBack.Contexts;
using Native.Core.Models.Tracks;
using Native.Core.PlayBack;
using Native.Core.Tests.Support;

namespace Native.Core.Tests.PlayBack
{
    /// <summary>
    /// Builds valid queue snapshots for scripted remote responses. Entry <c>n</c> plays track <c>n</c>, so tests can
    /// refer to both by one number. Every track is 123 seconds long.
    /// </summary>
    internal static class PlaybackSnapshotFactory
    {
        public const double TrackDuration = 123;

        public static Guid TrackId(int number) => Guid.Parse($"ad000000-0000-0000-0000-{number:000000000000}");

        public static Guid EntryId(int number) => Guid.Parse($"ed000000-0000-0000-0000-{number:000000000000}");

        public static PlaybackTrack Track(int number) =>
            new(TrackId(number), $"Queued track {number}", "Artist", "owner", TrackDuration);

        public static PlaybackSnapshot Create(long version, IReadOnlyList<int> entries, int? current, Guid? activeDevice,
            bool isPlaying, double positionSeconds, long positionRevision, bool shuffle,
            PlaybackRepeatMode repeat)
        {
            var items = entries
                .Select((number, index) => new PlaybackQueueEntry(
                    EntryId(number),
                    TrackId(number),
                    null,
                    index,
                    PlaybackEntryOrigin.Track))
                .ToArray();

            var currentEntry = current is { } currentNumber ? EntryId(currentNumber) : (Guid?)null;
            var context = current is { } contextNumber ? new TrackPlaybackContext(TrackId(contextNumber)) : null;
            var state = new PlaybackState(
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

            return new PlaybackSnapshot(version, state, entries.Select(Track).ToArray());
        }

        public static HttpResponseMessage Respond(PlaybackSnapshot snapshot) =>
            TestResponses.JsonText(
                JsonSerializer.Serialize(snapshot, PlaybackJsonContext.Default.PlaybackSnapshot),
                statusCode: HttpStatusCode.OK);

        /// <summary>The JSON type of a command body, such as "Seek" or "Checkpoint".</summary>
        public static string OperationType(string? body)
        {
            using var document = JsonDocument.Parse(body!);
            return document.RootElement.GetProperty("operation").GetProperty("type").GetString()!;
        }
    }
}
