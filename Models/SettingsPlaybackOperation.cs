using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record SettingsPlaybackOperation(IReadOnlyList<PlaybackSetting> Changes) : PlaybackOperation;
