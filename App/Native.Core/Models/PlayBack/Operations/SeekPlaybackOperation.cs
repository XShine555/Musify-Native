using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record SeekPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlaybackOperation;
