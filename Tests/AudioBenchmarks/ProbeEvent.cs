using Musify.Native.Core.PlayBack;

namespace Musify.Native.AudioBenchmarks
{
    sealed record ProbeEvent(long Timestamp, MediaPlaybackState State);
}
