using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;

namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record StartPlaybackOperation(
        PlaybackContext Context,
        PlaybackStart Start,
        bool Shuffle = false) : PlaybackOperation;
}
