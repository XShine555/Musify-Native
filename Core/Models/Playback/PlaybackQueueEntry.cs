using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.Playback
{
    public sealed record PlaybackQueueEntry(
        Guid Id,
        Guid TrackId,
        Guid? SourceItemId,
        long OriginalOrder,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackEntryOrigin>))] PlaybackEntryOrigin Origin,
        bool IsPriority = false);
}
