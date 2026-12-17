using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record PlayBackDevice(
        Guid Id,
        string Name,
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlayBackDeviceType>))] PlayBackDeviceType Type,
        bool IsActive);
}
