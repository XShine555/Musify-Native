using System.Globalization;
using System.Text;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Lists;

namespace Musify.Native.Core.Pages.Admin.Overview
{
    public sealed class AdminStorageSummary
    {
        const double PercentScale = 100;

        static readonly CompositeFormat _usedOfCapacity = CompositeFormat.Parse(UiText.StorageUsedOfCapacityFormat);

        static readonly CompositeFormat _free = CompositeFormat.Parse(UiText.StorageFreeFormat);

        public AdminStorageSummary(StorageUsage usage)
        {
            AdminStorageSegment[] segments =
            [
                CreateSegment(usage, AdminStorageCategory.Audio, UiText.AudioFiles, UiText.Audio, usage.AudioBytes),
                CreateSegment(usage, AdminStorageCategory.Images, UiText.ImagesAndCovers, UiText.Images, usage.ImageBytes),
                CreateSegment(usage, AdminStorageCategory.Metadata, UiText.LyricsAndMetadata, UiText.Lyrics, usage.MetadataBytes)
            ];
            var usedBytes = Math.Max(usage.AudioBytes, 0) + Math.Max(usage.ImageBytes, 0) + Math.Max(usage.MetadataBytes, 0);
            var freeBytes = Math.Max(usage.CapacityBytes - usedBytes, 0);

            UsedLabel = AdminDisplayFormat.StorageSize(usedBytes);
            CapacityLabel = AdminDisplayFormat.StorageSize(usage.CapacityBytes);
            FreeLabel = AdminDisplayFormat.StorageSize(freeBytes);
            Segments = segments;
        }

        public string UsedLabel { get; }

        public string CapacityLabel { get; }

        public string FreeLabel { get; }

        public string UsedOfCapacityText =>
            string.Format(CultureInfo.InvariantCulture, _usedOfCapacity, UsedLabel, CapacityLabel);

        public string FreeText => string.Format(CultureInfo.InvariantCulture, _free, FreeLabel);

        public IReadOnlyList<AdminStorageSegment> Segments { get; }

        static AdminStorageSegment CreateSegment(
            StorageUsage usage,
            AdminStorageCategory category,
            string label,
            string compactLabel,
            long bytes)
        {
            var percent = usage.CapacityBytes > 0
                ? Math.Min((double)Math.Max(bytes, 0) / usage.CapacityBytes * PercentScale, PercentScale)
                : 0;
            return new AdminStorageSegment(category, label, compactLabel, AdminDisplayFormat.StorageSize(bytes), percent);
        }
    }
}
