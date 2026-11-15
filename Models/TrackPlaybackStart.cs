using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record TrackPlaybackStart(Guid TrackId) : PlaybackStart;
