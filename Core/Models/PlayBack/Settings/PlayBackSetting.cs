using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Settings
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(ShufflePlayBackSetting), "Shuffle")]
    [JsonDerivedType(typeof(RepeatPlayBackSetting), "Repeat")]
    public abstract record PlayBackSetting;
}
