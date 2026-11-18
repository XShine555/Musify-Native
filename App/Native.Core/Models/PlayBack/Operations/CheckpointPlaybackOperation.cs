using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record CheckpointPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds, bool IsPlaying) : PlaybackOperation;
