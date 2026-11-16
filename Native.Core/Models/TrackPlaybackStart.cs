using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record TrackPlaybackStart(Guid TrackId) : PlaybackStart;
