using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record AlbumPlaybackContext(Guid Id) : PlaybackContext;
