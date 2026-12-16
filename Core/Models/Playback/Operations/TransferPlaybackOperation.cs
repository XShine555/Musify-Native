namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record TransferPlaybackOperation(Guid TargetDeviceId) : PlaybackOperation;
}
