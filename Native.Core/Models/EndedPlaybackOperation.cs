using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record EndedPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
