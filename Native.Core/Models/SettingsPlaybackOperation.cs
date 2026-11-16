using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record SettingsPlaybackOperation(IReadOnlyList<PlaybackSetting> Changes) : PlaybackOperation;
