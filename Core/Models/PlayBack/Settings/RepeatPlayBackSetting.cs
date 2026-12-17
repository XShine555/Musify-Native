using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Settings
{
    public sealed record RepeatPlayBackSetting(
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlayBackRepeatMode>))] PlayBackRepeatMode Repeat)
        : PlayBackSetting;
}
