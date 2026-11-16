using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record SetPlayingPlaybackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlaybackOperation;
