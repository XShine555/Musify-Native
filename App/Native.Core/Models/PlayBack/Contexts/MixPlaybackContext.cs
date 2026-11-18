using System.Text.Json.Serialization;

namespace Native.Core.Models.PlayBack.Contexts;

public sealed record MixPlaybackContext(Guid Id) : PlaybackContext;
