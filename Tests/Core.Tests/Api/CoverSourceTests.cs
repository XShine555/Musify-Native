using Musify.Native.Core.Api;

namespace Musify.Native.Core.Tests.Api
{
    public sealed class CoverSourceTests
    {
        [Theory]
        [InlineData(1, 64)]
        [InlineData(64, 64)]
        [InlineData(65, 128)]
        [InlineData(96, 128)]
        [InlineData(128, 128)]
        [InlineData(129, 256)]
        [InlineData(256, 256)]
        [InlineData(257, 512)]
        [InlineData(2000, 512)]
        public void BucketPixelsRoundsUpToTheNextSharedSize(double pixels, int expected) =>
            Assert.Equal(expected, CoverSource.BucketPixels(pixels));

        [Theory]
        [InlineData(64, CoverSize.Small)]
        [InlineData(128, CoverSize.Small)]
        [InlineData(256, CoverSize.Medium)]
        [InlineData(512, CoverSize.Large)]
        public void SizeForPixelsPicksTheSmallestVariantThatCoversTheBucket(int bucketPixels, CoverSize expected) =>
            Assert.Equal(expected, CoverSource.SizeForPixels(bucketPixels));

        [Fact]
        public void UnknownSizeSelectsNoVariant()
        {
            var cover = new CoverSource("s", "m", "l");

            Assert.Throws<ArgumentOutOfRangeException>(() => cover.Select(CoverSize.Unknown));
            Assert.Throws<ArgumentOutOfRangeException>(() => CoverSource.NativePixels(CoverSize.Unknown));
        }

        [Theory]
        [InlineData(CoverSize.Small, "s")]
        [InlineData(CoverSize.Medium, "m")]
        [InlineData(CoverSize.Large, "l")]
        public void SelectReturnsTheMatchingVariantAddress(CoverSize size, string expected) =>
            Assert.Equal(expected, new CoverSource("s", "m", "l").Select(size));

        [Theory]
        [InlineData(48, 2, CoverSize.Small)]
        [InlineData(64, 2, CoverSize.Small)]
        [InlineData(185, 1, CoverSize.Medium)]
        [InlineData(185, 2, CoverSize.Large)]
        [InlineData(136, 1, CoverSize.Medium)]
        [InlineData(208, 2, CoverSize.Large)]
        public void DisplayedSizeAtRenderScalingChoosesTheVariant(double dip, double scaling, CoverSize expected) =>
            Assert.Equal(expected, CoverSource.SizeForPixels(CoverSource.BucketPixels(dip * scaling)));
    }
}
