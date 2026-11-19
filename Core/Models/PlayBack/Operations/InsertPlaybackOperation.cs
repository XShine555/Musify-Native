using System.Text.Json.Serialization;
using Musify.Native.Core.Models.PlayBack.Contexts;

namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record InsertPlaybackOperation(
        PlaybackContext Context,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackQueuePlacement>))]
        PlaybackQueuePlacement Placement)
        : PlaybackOperation;
}
