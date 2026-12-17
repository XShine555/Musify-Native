using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Activity;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Admin.Overview;

namespace Musify.Native.Core.Tests.Pages.Admin
{
    public sealed class AdminDisplayFormatTests
    {
        [Theory]
        [InlineData(0L, "0 B")]
        [InlineData(999L, "999 B")]
        [InlineData(1_500_000_000L, "1.5 GB")]
        [InlineData(46_100_000_000L, "46.1 GB")]
        [InlineData(100_000_000_000L, "100 GB")]
        public void StorageSizesUseTheWebDecimalUnits(long bytes, string expected) =>
            Assert.Equal(expected, AdminDisplayFormat.StorageSize(bytes));

        [Fact]
        public void ActivityDatesAreShownInUtcLikeTheWeb() =>
            Assert.Equal(
                "Oct 21, 2026, 14:32",
                AdminDisplayFormat.ActivityDate(new DateTime(2026, 10, 21, 14, 32, 0, DateTimeKind.Utc)));

        [Fact]
        public void CountsUseGroupedDigits() => Assert.Equal("1,284", AdminDisplayFormat.Count(1284));

        [Theory]
        [InlineData(AdminResourceKind.Track, AdminChange.Updated, "Song updated")]
        [InlineData(AdminResourceKind.Playlist, AdminChange.CoAuthorRemoved, "Playlist co-author removed")]
        [InlineData(AdminResourceKind.Album, AdminChange.OwnerTransferred, "Album owner transferred")]
        [InlineData(AdminResourceKind.Track, AdminChange.Unknown, "Song changed")]
        public void ChangesNameTheResourceAndWhatHappened(AdminResourceKind kind, AdminChange change, string expected) =>
            Assert.Equal(expected, AdminDisplayFormat.Change(kind, change));

        [Fact]
        public void ActivityAboutUnknownResourcesIsDropped()
        {
            var date = new DateTime(2026, 10, 21, 14, 32, 0, DateTimeKind.Utc);
            AdminActivity[] activity =
            [
                new AdminActivity(Guid.NewGuid(), "1", "Admin", AdminResourceKind.Unknown, Guid.NewGuid(), "Hidden",
                    AdminChange.Updated, "Reason", date),
                new AdminActivity(Guid.NewGuid(), "1", "Admin", AdminResourceKind.Album, Guid.NewGuid(), "Shown",
                    AdminChange.Deleted, "Reason", date)
            ];

            var item = Assert.Single(AdminActivityItem.CreateAll(activity));

            Assert.Equal("Album deleted", item.Change);
            Assert.Equal("Admin, Oct 21, 2026, 14:32", item.ActorAndDateText);
        }

        [Fact]
        public void StorageSummarySharesTheCapacityBetweenCategories()
        {
            var summary = new AdminStorageSummary(new StorageUsage(
                CapacityBytes: 100_000_000_000,
                UsedBytes: 46_100_000_000,
                AudioBytes: 38_400_000_000,
                ImageBytes: 6_200_000_000,
                MetadataBytes: 1_500_000_000,
                MeasuredAt: DateTime.UnixEpoch));

            Assert.Equal("46.1 GB used of 100 GB", summary.UsedOfCapacityText);
            Assert.Equal(", 53.9 GB free", summary.FreeText);
            Assert.Equal([38.4, 6.2, 1.5], summary.Segments.Select(segment => Math.Round(segment.PercentOfCapacity, 1)));
            Assert.Equal(["Audio", "Images", "Lyrics"], summary.Segments.Select(segment => segment.CompactLabel));
        }
    }
}
