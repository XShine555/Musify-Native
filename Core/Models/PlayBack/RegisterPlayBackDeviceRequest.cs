using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record RegisterPlayBackDeviceRequest(
        Guid DeviceId,
        string Name,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlayBackDeviceType>))] PlayBackDeviceType Type);
}
