using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record PlaybackSnapshot(long Version, PlaybackState State, IReadOnlyList<PlaybackTrack> Tracks);
