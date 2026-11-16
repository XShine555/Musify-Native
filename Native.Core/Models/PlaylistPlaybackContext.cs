using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record PlaylistPlaybackContext(Guid Id) : PlaybackContext;
