using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Library
{
    public sealed class AccountChangeWriteTests(AccountChangeWriteFixture fixture)
        : IClassFixture<AccountChangeWriteFixture>
    {
        [Theory]
        [InlineData("An account change during cover upload prevents the follow-up track update")]
        [InlineData("An account change during cover upload prevents the follow-up album create")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
