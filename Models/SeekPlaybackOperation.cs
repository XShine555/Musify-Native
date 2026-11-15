using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record SeekPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlaybackOperation;
