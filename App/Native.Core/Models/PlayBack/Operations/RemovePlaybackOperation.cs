using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record RemovePlaybackOperation(Guid EntryId) : PlaybackOperation;
