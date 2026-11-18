using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record NextPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
