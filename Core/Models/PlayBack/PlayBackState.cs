using System.Text.Json.Serialization;
using Musify.Native.Core.Models.PlayBack.Contexts;

namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record PlayBackState(
        IReadOnlyList<PlayBackQueueEntry> Items,
        Guid? CurrentEntryId,
        PlayBackContext? Context,
        bool Shuffle,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlayBackRepeatMode>))] PlayBackRepeatMode Repeat,
        Guid? ActiveDeviceId,
        DateTime? UpdatedAt,
        double PositionSeconds,
        long PositionRevision,
        bool IsPlaying)
    {
        public bool? IsAutoplayEnabled { get; init; }
    }
}
