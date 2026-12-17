namespace Musify.Native.Core.Pages.Admin.Overview
{
    public sealed record AdminStorageSegment(
        AdminStorageCategory Category,
        string Label,
        string CompactLabel,
        string SizeLabel,
        double PercentOfCapacity)
    {
        public bool IsImages => Category == AdminStorageCategory.Images;

        public bool IsMetadata => Category == AdminStorageCategory.Metadata;
    }
}
