using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record SelectionPlaybackContext(IReadOnlyList<Guid> TrackIds) : PlaybackContext;
