namespace Native.Core.Tests.Scenarios
{
    // A scenario runs one ordered sequence of steps once per test class. Each named check is recorded,
    // and one [Theory] case per check asserts that the recorded result passed.
    public abstract class ScenarioFixture : IAsyncLifetime
    {
        private readonly List<ScenarioResult> _results = [];

        private string? _error;

        public async ValueTask InitializeAsync()
        {
            try
            {
                await RunAsync();
            }
            catch (Exception exception)
            {
                _error = exception.ToString();
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void AssertPassed(string name)
        {
            var matches = _results.Where(result => result.Name == name).ToArray();
            if (matches.Length == 0)
            {
                Assert.Fail(
                    $"Check was not reached: {name}"
                    + (_error is null ? string.Empty : Environment.NewLine + _error));
            }

            Assert.True(matches.All(result => result.Passed), $"Failed: {name}");
        }

        protected abstract Task RunAsync();

        protected void Check(bool condition, string name) => _results.Add(new ScenarioResult(name, condition));
    }
}
