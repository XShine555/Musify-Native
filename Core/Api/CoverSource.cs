using System.Globalization;

namespace Musify.Native.Core.Api
{
    public sealed record CoverSource(string Small, string Medium, string Large)
    {
        public const int SmallPixels = 128;

        public const int MediumPixels = 256;

        public const int LargePixels = 512;

        const int MinimumBucketPixels = 64;

        public static int BucketPixels(double pixels)
        {
            var bucket = MinimumBucketPixels;
            while (bucket < LargePixels && pixels > bucket)
                bucket *= 2;

            return bucket;
        }

        public static int NativePixels(CoverSize size) => size switch
        {
            CoverSize.Small => SmallPixels,
            CoverSize.Medium => MediumPixels,
            CoverSize.Large => LargePixels,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };

        public static CoverSize SizeForPixels(int bucketPixels)
        {
            if (bucketPixels <= SmallPixels)
                return CoverSize.Small;

            return bucketPixels <= MediumPixels ? CoverSize.Medium : CoverSize.Large;
        }

        // Cover URLs do not change when the picture does, and decoded covers are cached by URL, so the version of the
        // entity is appended. The API ignores the extra query value. Without a known update time there is no version.
        public static CoverSource Versioned(Func<CoverSize, Uri> coverUri, DateTime? updatedAt, string? imageKey)
        {
            var version = DescribeVersion(updatedAt, imageKey);

            return new CoverSource(
                Small: AppendVersion(coverUri(CoverSize.Small), version),
                Medium: AppendVersion(coverUri(CoverSize.Medium), version),
                Large: AppendVersion(coverUri(CoverSize.Large), version));
        }

        public string Select(CoverSize size) => size switch
        {
            CoverSize.Small => Small,
            CoverSize.Medium => Medium,
            CoverSize.Large => Large,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };

        static string? DescribeVersion(DateTime? updatedAt, string? imageKey)
        {
            if (!updatedAt.HasValue)
                return imageKey == null ? null : Uri.EscapeDataString(imageKey);

            var ticks = updatedAt.Value.Ticks.ToString(CultureInfo.InvariantCulture);

            return Uri.EscapeDataString(imageKey == null ? ticks : $"{ticks}-{imageKey}");
        }

        static string AppendVersion(Uri uri, string? version) => version == null ? uri.ToString() : $"{uri}&v={version}";
    }
}
