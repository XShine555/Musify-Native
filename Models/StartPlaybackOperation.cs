using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record StartPlaybackOperation(PlaybackContext Context, PlaybackStart Start, bool Shuffle = false) : PlaybackOperation;
