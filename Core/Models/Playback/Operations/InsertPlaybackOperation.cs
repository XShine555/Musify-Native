using System.Text.Json.Serialization;
using Musify.Native.Core.Models.Playback.Contexts;

namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record InsertPlaybackOperation(
        PlaybackContext Context,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackQueuePlacement>))]
        PlaybackQueuePlacement Placement)
        : PlaybackOperation;
}
