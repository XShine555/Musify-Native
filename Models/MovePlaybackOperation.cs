using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record MovePlaybackOperation(Guid EntryId, Guid BeforeEntryId) : PlaybackOperation;
