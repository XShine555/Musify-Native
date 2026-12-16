using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.Playback.Settings
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(ShufflePlaybackSetting), "Shuffle")]
    [JsonDerivedType(typeof(RepeatPlaybackSetting), "Repeat")]
    public abstract record PlaybackSetting;
}
