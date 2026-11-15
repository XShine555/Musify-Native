using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record RemovePlaybackOperation(Guid EntryId) : PlaybackOperation;
