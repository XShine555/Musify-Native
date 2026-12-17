using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Starts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(BeginningPlayBackStart), "Beginning")]
    [JsonDerivedType(typeof(TrackPlayBackStart), "Track")]
    [JsonDerivedType(typeof(SourceItemPlayBackStart), "SourceItem")]
    public abstract record PlayBackStart;
}
