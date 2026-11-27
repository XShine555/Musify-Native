namespace Musify.Native.Core.Models.Admin
{
    public sealed record StorageUsage(
        long CapacityBytes,
        long UsedBytes,
        long AudioBytes,
        long ImageBytes,
        long MetadataBytes,
        DateTime MeasuredAt);
}
