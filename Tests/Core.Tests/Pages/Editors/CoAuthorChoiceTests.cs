using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Pages.Editors;
using Xunit;

namespace Musify.Native.Core.Tests.Pages.Editors
{
    public sealed class CoAuthorChoiceTests
    {
        [Fact]
        public void AnInvitationThatIsNotAcceptedIsMarkedAsPending()
        {
            var choice = new CoAuthorChoice("user", "Nora Vega", CoAuthorStatus.Pending);

            Assert.True(choice.IsPending);
            Assert.Equal("Pending", choice.StatusText);
        }

        [Fact]
        public void AnAcceptedCoauthorHasNoStatusText()
        {
            var choice = new CoAuthorChoice("user", "Alex Rivera", CoAuthorStatus.Accepted);

            Assert.False(choice.IsPending);
            Assert.Equal(string.Empty, choice.StatusText);
        }
    }
}
