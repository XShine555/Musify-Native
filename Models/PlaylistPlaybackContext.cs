using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record PlaylistPlaybackContext(Guid Id) : PlaybackContext;
