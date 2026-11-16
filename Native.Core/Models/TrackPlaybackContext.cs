using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record TrackPlaybackContext(Guid Id) : PlaybackContext;
