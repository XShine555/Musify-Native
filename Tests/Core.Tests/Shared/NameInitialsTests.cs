using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Tests.Shared
{
    public sealed class NameInitialsTests
    {
        [Theory]
        [InlineData("", "")]
        [InlineData("ana", "A")]
        [InlineData("ana maria", "AM")]
        [InlineData("  ana   maria  lopez ", "AM")]
        public void FromNameUsesTheFirstLetterOfTheFirstTwoWords(string name, string expected) =>
            Assert.Equal(expected, NameInitials.FromName(name));
    }
}
