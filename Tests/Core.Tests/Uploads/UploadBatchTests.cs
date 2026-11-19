using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Uploads
{
    public sealed class UploadBatchTests(UploadBatchFixture fixture) : IClassFixture<UploadBatchFixture>
    {
        [Theory]
        [InlineData("Concurrent submission and removal cannot change an active batch")]
        [InlineData("A failure preserves completed uploads and stops later requests")]
        [InlineData("Audio and cover streams close after success and failure")]
        [InlineData("Submitting remaining files never resends a failed or completed creation")]
        [InlineData("Incomplete files stay in review without upload requests")]
        [InlineData("An active batch submits the reviewed snapshot even if a draft changes asynchronously")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
