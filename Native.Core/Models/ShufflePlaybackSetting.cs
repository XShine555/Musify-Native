using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record ShufflePlaybackSetting(bool Shuffle) : PlaybackSetting;
