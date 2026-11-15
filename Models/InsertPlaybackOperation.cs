using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record InsertPlaybackOperation(PlaybackContext Context, [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackQueuePlacement>))] PlaybackQueuePlacement Placement) : PlaybackOperation;
