using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Session
{
    public sealed class SessionStateTests(SessionStateFixture fixture) : IClassFixture<SessionStateFixture>
    {
        [Theory]
        [InlineData("Initial session snapshot")]
        [InlineData("Same-account event advances epoch and preserves identity")]
        [InlineData("Changed observes the previous lease already invalidated and canceled")]
        [InlineData("Account switch advances epoch and reports identity change")]
        [InlineData("Sign-out is an identity change")]
        [InlineData("Repeated anonymous event advances epoch without changing identity")]
        [InlineData("Signed-in lease requirement is enforced")]
        [InlineData("Caller cancellation invalidates its lease")]
        [InlineData("Caller-canceled lease rejects commit")]
        [InlineData("Ignored cancellation cannot commit a late successful response")]
        [InlineData("Ignored cancellation cannot surface a late stale failure")]
        [InlineData("Expected sign-in change does not cancel its transition token")]
        [InlineData("Same-account restore change does not cancel its transition token")]
        [InlineData("Disposal cancels a pending auth transition")]
        [InlineData("Dispose is idempotent and unsubscribes authentication events")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
