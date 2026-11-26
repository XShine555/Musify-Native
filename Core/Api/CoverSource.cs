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

        public string Select(CoverSize size) => size switch
        {
            CoverSize.Small => Small,
            CoverSize.Medium => Medium,
            CoverSize.Large => Large,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }
}
