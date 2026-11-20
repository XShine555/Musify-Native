namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record TransferPlaybackOperation(Guid TargetDeviceId) : PlaybackOperation;
}
