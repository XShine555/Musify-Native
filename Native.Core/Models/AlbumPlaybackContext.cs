using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record AlbumPlaybackContext(Guid Id) : PlaybackContext;
