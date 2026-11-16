using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record MixPlaybackContext(Guid Id) : PlaybackContext;
