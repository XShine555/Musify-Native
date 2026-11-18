using System.Text.Json.Serialization;
using Native.Core.Models.PlayBack.Settings;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record SettingsPlaybackOperation(IReadOnlyList<PlaybackSetting> Changes) : PlaybackOperation;
