using System.Text.Json.Serialization;
using Native.Core.Models.PlayBack.Contexts;
using Native.Core.Models.PlayBack.Starts;

namespace Native.Core.Models.PlayBack.Operations;

public sealed record StartPlaybackOperation(PlaybackContext Context, PlaybackStart Start, bool Shuffle = false) : PlaybackOperation;
