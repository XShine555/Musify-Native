using Musify.Native.Core.Models.Playback.Contexts;
using Musify.Native.Core.Models.Playback.Starts;

namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record StartPlaybackOperation(
        PlaybackContext Context,
        PlaybackStart Start,
        bool Shuffle = false) : PlaybackOperation;
}
