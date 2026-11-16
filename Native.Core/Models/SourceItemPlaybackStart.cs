using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record SourceItemPlaybackStart(Guid SourceItemId) : PlaybackStart;
