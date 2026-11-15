using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record SelectPlaybackOperation(Guid EntryId) : PlaybackOperation;
