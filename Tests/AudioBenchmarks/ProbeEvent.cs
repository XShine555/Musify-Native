using Musify.Native.Core.Playback;

namespace Musify.Native.AudioBenchmarks
{
    sealed record ProbeEvent(long Timestamp, MediaPlaybackState State);
}
