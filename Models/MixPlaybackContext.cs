using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record MixPlaybackContext(Guid Id) : PlaybackContext;
