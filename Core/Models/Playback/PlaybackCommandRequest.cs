using Musify.Native.Core.Models.Playback.Operations;

namespace Musify.Native.Core.Models.Playback
{
    public sealed record PlaybackCommandRequest(
        Guid CommandId,
        long ExpectedVersion,
        Guid DeviceId,
        PlaybackOperation Operation);
}
