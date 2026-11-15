using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record MoveToEndPlaybackOperation(Guid EntryId) : PlaybackOperation;
