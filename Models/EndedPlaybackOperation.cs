using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record EndedPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
