using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record TrackPlaybackContext(Guid Id) : PlaybackContext;
