using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record NextPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
