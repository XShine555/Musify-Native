using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record SelectionPlaybackContext(IReadOnlyList<Guid> TrackIds) : PlaybackContext;
