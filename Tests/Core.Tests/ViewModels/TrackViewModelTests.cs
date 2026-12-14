using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;
using Xunit;

namespace Musify.Native.Core.Tests.ViewModels
{
    public sealed class TrackViewModelTests
    {
        [Fact]
        public void CoauthorsAreListedByName()
        {
            var row = CreateRow([new CoAuthor("first", "Alex Rivera"), new CoAuthor("second", "Liam Park")]);

            Assert.Equal("Alex Rivera, Liam Park", row.CoauthorsText);
        }

        [Fact]
        public void ASongWithoutCoauthorsShowsADash()
        {
            var row = CreateRow([]);

            Assert.Equal("-", row.CoauthorsText);
        }

        static TrackViewModel CreateRow(IReadOnlyList<CoAuthor> coauthors) =>
            new TrackViewModel(
                new Track(
                    Guid.NewGuid(), "Title", "Artist", TrackAudioStatus.Completed, 60, 0,
                    DateTime.UnixEpoch, DateTime.UnixEpoch, "owner", [], IsExplicit: false)
                {
                    CoAuthors = coauthors
                },
                new InertViewModelActions(),
                new TrackRowOptions(IsLiked: false, Cover: null, QueueEntryId: null));
    }
}
