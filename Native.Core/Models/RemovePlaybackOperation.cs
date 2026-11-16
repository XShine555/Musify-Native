using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record RemovePlaybackOperation(Guid EntryId) : PlaybackOperation;
