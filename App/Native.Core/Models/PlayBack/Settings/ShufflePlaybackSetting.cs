using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Settings;

public sealed record ShufflePlaybackSetting(bool Shuffle) : PlaybackSetting;
