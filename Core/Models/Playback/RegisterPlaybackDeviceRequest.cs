using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.Playback
{
    public sealed record RegisterPlaybackDeviceRequest(
        Guid DeviceId,
        string Name,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackDeviceType>))] PlaybackDeviceType Type);
}
