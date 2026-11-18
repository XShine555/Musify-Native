using Native.Core.Models.PlayBack.Operations;

namespace Native.Core.Models.PlayBack
{
    public sealed record PlaybackCommandRequest(
        Guid CommandId,
        long ExpectedVersion,
        Guid DeviceId,
        PlaybackOperation Operation);
}
