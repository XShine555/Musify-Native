using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Starts;

public sealed record SourceItemPlaybackStart(Guid SourceItemId) : PlaybackStart;
