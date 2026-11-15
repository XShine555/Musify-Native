using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record NextPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
