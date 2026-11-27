using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.ViewModels
{
    public sealed class GenreFilterViewModelTests
    {
        [Fact]
        public void TheMenuStartsWithAllGenresThenTheGenreNames()
        {
            var filter = new GenreFilterViewModel();

            filter.SetGenres(["Pop", "HipHop"]);

            Assert.Equal(["All genres", "Pop", "Hip Hop"], filter.Options.Select(option => option.Label));
            Assert.True(filter.Options[0].IsSelected);
        }

        [Fact]
        public void SearchingKeepsAllGenresAndTheMatchingNames()
        {
            var filter = new GenreFilterViewModel();
            filter.SetGenres(["Pop", "KPop", "Rock"]);

            filter.SearchText = "po";

            Assert.Equal(["All genres", "Pop", "K-Pop"], filter.Options.Select(option => option.Label));
        }

        [Fact]
        public void ChoosingAGenreSelectsItAndReportsTheChange()
        {
            var filter = new GenreFilterViewModel();
            filter.SetGenres(["Pop", "Rock"]);
            var changes = 0;
            filter.SelectionChanged += (_, _) => changes++;

            filter.ChooseCommand.Execute(filter.Options.Single(option => option.Value == "Rock"));

            Assert.Equal("Rock", filter.Selected);
            Assert.Equal("Rock", filter.DisplayText);
            Assert.True(filter.Options.Single(option => option.Value == "Rock").IsSelected);
            Assert.Equal(1, changes);
        }

        [Fact]
        public void TheTriggerKeepsTheChosenGenreWhileTheSearchHidesIt()
        {
            var filter = new GenreFilterViewModel();
            filter.SetGenres(["Pop", "Rock"]);
            filter.Selected = "Rock";

            filter.SearchText = "pop";

            Assert.DoesNotContain(filter.Options, option => option.Value == "Rock");
            Assert.Equal("Rock", filter.DisplayText);
        }

        [Fact]
        public void ResetClearsTheChoiceAndTheSearchWithoutReportingAChange()
        {
            var filter = new GenreFilterViewModel();
            filter.SetGenres(["Pop"]);
            filter.Selected = "Pop";
            filter.SearchText = "p";
            var changes = 0;
            filter.SelectionChanged += (_, _) => changes++;

            filter.Reset();

            Assert.Null(filter.Selected);
            Assert.Empty(filter.SearchText);
            Assert.Equal(0, changes);
        }
    }
}
