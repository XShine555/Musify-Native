using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record PlayBackQueueEntry(
        Guid Id,
        Guid TrackId,
        Guid? SourceItemId,
        long OriginalOrder,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlayBackEntryOrigin>))] PlayBackEntryOrigin Origin,
        bool IsPriority = false);
}
