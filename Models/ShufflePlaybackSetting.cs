using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record ShufflePlaybackSetting(bool Shuffle) : PlaybackSetting;
