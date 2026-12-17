using System.Text.Json.Serialization;
using Musify.Native.Core.Models.PlayBack.Contexts;

namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record InsertPlayBackOperation(
        PlayBackContext Context,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlayBackQueuePlacement>))]
        PlayBackQueuePlacement Placement)
        : PlayBackOperation;
}
