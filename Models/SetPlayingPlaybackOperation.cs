using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record SetPlayingPlaybackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlaybackOperation;
