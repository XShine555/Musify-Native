using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record EndedPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
