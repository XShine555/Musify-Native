using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Starts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(BeginningPlaybackStart), "Beginning")]
    [JsonDerivedType(typeof(TrackPlaybackStart), "Track")]
    [JsonDerivedType(typeof(SourceItemPlaybackStart), "SourceItem")]
    public abstract record PlaybackStart;
}
