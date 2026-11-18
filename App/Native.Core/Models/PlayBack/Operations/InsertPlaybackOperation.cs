using System.Text.Json.Serialization;
using Native.Core.Models.PlayBack.Contexts;

namespace Native.Core.Models.PlayBack.Operations
{
    public sealed record InsertPlaybackOperation(
        PlaybackContext Context,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackQueuePlacement>))]
        PlaybackQueuePlacement Placement)
        : PlaybackOperation;
}
