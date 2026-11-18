using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack;

public sealed record PlaybackSnapshot(long Version, PlaybackState State, IReadOnlyList<PlaybackTrack> Tracks);
