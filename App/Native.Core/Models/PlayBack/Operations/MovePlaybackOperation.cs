using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record MovePlaybackOperation(Guid EntryId, Guid BeforeEntryId) : PlaybackOperation;
