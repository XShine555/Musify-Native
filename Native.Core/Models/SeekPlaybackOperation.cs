using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record SeekPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlaybackOperation;
