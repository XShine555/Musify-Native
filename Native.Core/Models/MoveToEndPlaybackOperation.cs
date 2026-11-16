using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record MoveToEndPlaybackOperation(Guid EntryId) : PlaybackOperation;
