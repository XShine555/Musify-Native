using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    /// <summary>
    /// Builds valid queue snapshots for scripted remote responses. Entry <c>n</c> plays track <c>n</c>, so tests can
    /// refer to both by one number. Every track is 123 seconds long.
    /// </summary>
    static class PlaybackSnapshotFactory
    {
        public const double TrackDuration = 123;

        public static Guid TrackId(int number) => Guid.Parse($"ad000000-0000-0000-0000-{number:000000000000}");

        public static Guid EntryId(int number) => Guid.Parse($"ed000000-0000-0000-0000-{number:000000000000}");

        public static PlaybackTrack Track(int number) =>
            new PlaybackTrack(TrackId(number), $"Queued track {number}", "Artist", "owner", TrackDuration);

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

            var currentEntry = current != null ? EntryId(current.Value) : (Guid?)null;
            var context = current != null ? new TrackPlaybackContext(TrackId(current.Value)) : null;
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
