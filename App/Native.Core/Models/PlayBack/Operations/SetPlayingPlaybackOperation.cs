using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record SetPlayingPlaybackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlaybackOperation;
