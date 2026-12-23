using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Session
{
    public sealed class LatestRequestTests : IDisposable
    {
        readonly TestAuthentication _authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));

        readonly FakeTimeProvider _time = new FakeTimeProvider();

        readonly SessionState _session;

        readonly LatestRequest _requests;

        public LatestRequestTests()
        {
            _session = new SessionState(_authentication, NullLogger<SessionState>.Instance);
            _requests = new LatestRequest(_session, _time);
        }

        public void Dispose() => _session.Dispose();

        [Fact]
        public async Task ANewerRequestCancelsTheOlderOne()
        {
            var older = RunAsync((_, token) => Task.Delay(Timeout.Infinite, token), TimeSpan.Zero);

            var newer = await RunAsync((_, _) => Task.CompletedTask, TimeSpan.Zero);
            var superseded = await older;

            Assert.True(newer.IsLatest);
            Assert.False(superseded.IsLatest);
            Assert.Null(superseded.Error);
        }

        [Fact]
        public async Task AFailureIsReturnedToTheCaller()
        {
            var failure = new HttpRequestException("offline");

            var result = await RunAsync((_, _) => Task.FromException(failure), TimeSpan.Zero);

            Assert.True(result.IsLatest);
            Assert.Same(failure, result.Error);
        }

        [Fact]
        public async Task ATimeoutThatNobodyRequestedIsAFailure()
        {
            var result = await RunAsync((_, _) => throw new TaskCanceledException("timeout"), TimeSpan.Zero);

            Assert.IsType<TaskCanceledException>(result.Error);
        }

        [Fact]
        public async Task ASessionChangeEndsTheRequestWithoutAFailure()
        {
            var running = RunAsync((_, token) => Task.Delay(Timeout.Infinite, token), TimeSpan.Zero);

            _authentication.SetUser(null);
            var result = await running;

            Assert.True(result.IsLatest);
            Assert.Null(result.Error);
        }

        [Fact]
        public async Task TheWorkStartsAfterTheDelay()
        {
            var starts = 0;
            var running = RunAsync(
                (_, _) =>
                {
                    starts++;
                    return Task.CompletedTask;
                },
                TimeSpan.FromMilliseconds(250));

            Assert.Equal(0, starts);
            _time.Advance(TimeSpan.FromMilliseconds(250));
            await running;

            Assert.Equal(1, starts);
        }

        Task<RequestResult> RunAsync(Func<SessionLease, CancellationToken, Task> work, TimeSpan delay) =>
            _requests.RunAsync(work, delay, TestContext.Current.CancellationToken);
    }
}
