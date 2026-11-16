using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record StartPlaybackOperation(PlaybackContext Context, PlaybackStart Start, bool Shuffle = false) : PlaybackOperation;
