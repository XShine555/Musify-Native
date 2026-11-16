using System.Text.Json.Serialization;

namespace Native.Core.Models;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(BeginningPlaybackStart), "Beginning")]
[JsonDerivedType(typeof(TrackPlaybackStart), "Track")]
[JsonDerivedType(typeof(SourceItemPlaybackStart), "SourceItem")]
public abstract record PlaybackStart;
