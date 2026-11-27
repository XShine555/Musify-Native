using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.ViewModels
{
    public sealed class DropdownSearchTests
    {
        static readonly DropdownOption[] _options =
        [
            new DropdownOption("Pop", "Pop", IsEnabled: true, IsSelected: false),
            new DropdownOption("KPop", "K-Pop", IsEnabled: false, IsSelected: false),
            new DropdownOption("Rock", "Rock", IsEnabled: true, IsSelected: true)
        ];

        [Fact]
        public void TheSearchKeepsLabelsThatContainTheTextIgnoringCaseAndSpaces()
        {
            var result = DropdownSearch.Filter(_options, "  POP ", "None");

            Assert.Equal(["Pop", "KPop"], result.Select(option => option.Value));
        }

        [Fact]
        public void AnEmptySearchKeepsEveryOption()
        {
            var result = DropdownSearch.Filter(_options, string.Empty, "None");

            Assert.Equal(_options, result);
        }

        [Fact]
        public void ASearchWithoutMatchesShowsOneDisabledMessage()
        {
            var result = DropdownSearch.Filter(_options, "jazz", "No genres match this search");

            var message = Assert.Single(result);
            Assert.Equal("No genres match this search", message.Label);
            Assert.False(message.IsEnabled);
        }
    }
}
