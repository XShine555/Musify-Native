using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record CheckpointPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds, bool IsPlaying) : PlaybackOperation;
