namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record TransferPlayBackOperation(Guid TargetDeviceId) : PlayBackOperation;
}
