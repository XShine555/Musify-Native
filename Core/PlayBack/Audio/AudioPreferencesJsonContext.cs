using System.Text.Json.Serialization;

namespace Musify.Native.Core.PlayBack.Audio
{
    [JsonSerializable(typeof(AudioPreferences))]
    sealed partial class AudioPreferencesJsonContext : JsonSerializerContext;
}
