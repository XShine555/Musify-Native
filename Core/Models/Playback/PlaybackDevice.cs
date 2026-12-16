using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.Playback
{
    public sealed record PlaybackDevice(
        Guid Id,
        string Name,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackDeviceType>))] PlaybackDeviceType Type,
        bool IsActive);
}
