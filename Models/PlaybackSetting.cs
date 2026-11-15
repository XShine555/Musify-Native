using System.Text.Json.Serialization;

namespace Native.Models;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ShufflePlaybackSetting), "Shuffle")]
[JsonDerivedType(typeof(RepeatPlaybackSetting), "Repeat")]
public abstract record PlaybackSetting;
