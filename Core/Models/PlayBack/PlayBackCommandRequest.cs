using Musify.Native.Core.Models.PlayBack.Operations;

namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record PlayBackCommandRequest(
        Guid CommandId,
        long ExpectedVersion,
        Guid DeviceId,
        PlayBackOperation Operation);
}
