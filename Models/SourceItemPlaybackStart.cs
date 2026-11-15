using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record SourceItemPlaybackStart(Guid SourceItemId) : PlaybackStart;
