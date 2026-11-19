using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Settings
{
    public sealed record RepeatPlaybackSetting(
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackRepeatMode>))] PlaybackRepeatMode Repeat)
        : PlaybackSetting;
}
