using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record MovePlaybackOperation(Guid EntryId, Guid BeforeEntryId) : PlaybackOperation;
