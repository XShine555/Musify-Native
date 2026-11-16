using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record SelectPlaybackOperation(Guid EntryId) : PlaybackOperation;
