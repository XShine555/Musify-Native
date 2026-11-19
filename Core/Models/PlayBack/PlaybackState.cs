using System.Text.Json.Serialization;
using Musify.Native.Core.Models.PlayBack.Contexts;

namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record PlaybackState(
        IReadOnlyList<PlaybackQueueEntry> Items,
        Guid? CurrentEntryId,
        PlaybackContext? Context,
        bool Shuffle,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackRepeatMode>))] PlaybackRepeatMode Repeat,
        Guid? ActiveDeviceId,
        DateTime? UpdatedAt,
        double PositionSeconds,
        long PositionRevision,
        bool IsPlaying);
}
