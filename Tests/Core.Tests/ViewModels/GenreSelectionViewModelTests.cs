using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.ViewModels
{
    public sealed class GenreSelectionViewModelTests
    {
        readonly GenreSelectionViewModel _genres = new GenreSelectionViewModel();

        public GenreSelectionViewModelTests()
        {
            _genres.SetOptions(
            [
                new AvailableGenre("HipHop", []),
                new AvailableGenre("Classical", ["Metal"]),
                new AvailableGenre("Metal", [])
            ]);
        }

        [Fact]
        public void ASelectedGenreCannotBeAddedAgain()
        {
            _genres.AddCommand.Execute("HipHop");
            _genres.AddCommand.Execute("HipHop");

            Assert.Equal(["HipHop"], _genres.Selected);
            Assert.False(Option("HipHop").IsAvailable);
        }

        [Theory]
        [InlineData("Classical", "Metal")]
        [InlineData("Metal", "Classical")]
        public void IncompatibleGenresExcludeEachOther(string selected, string excluded)
        {
            _genres.AddCommand.Execute(selected);
            _genres.AddCommand.Execute(excluded);

            Assert.Equal([selected], _genres.Selected);
            Assert.False(Option(excluded).IsAvailable);
            Assert.True(Option("HipHop").IsAvailable);
        }

        [Fact]
        public void RemovingAGenreMakesItAndItsIncompatibleOnesAvailableAgain()
        {
            _genres.Select(["Classical"]);

            _genres.RemoveCommand.Execute("Classical");

            Assert.Empty(_genres.Selected);
            Assert.All(_genres.Options, option => Assert.True(option.IsAvailable));
        }

        [Fact]
        public void AnUnknownGenreIsNotAdded()
        {
            _genres.AddCommand.Execute("Polka");

            Assert.Empty(_genres.Selected);
        }

        [Fact]
        public void TheSearchMatchesTheDisplayedName()
        {
            _genres.SearchText = "hip h";

            Assert.Equal(["HipHop"], _genres.Options.Where(option => option.IsMatch).Select(option => option.Genre));
            Assert.False(_genres.HasNoMatch);

            _genres.SearchText = "polka";

            Assert.True(_genres.HasNoMatch);
        }

        GenreOptionViewModel Option(string genre) => _genres.Options.Single(option => option.Genre == genre);
    }
}
