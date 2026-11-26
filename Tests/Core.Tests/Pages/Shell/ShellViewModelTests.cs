using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class ShellViewModelTests : IDisposable
    {
        readonly TestAuthentication _authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));

        readonly SessionState _session;

        readonly List<string> _notifications = [];

        readonly ShellViewModel _shell;

        public ShellViewModelTests()
        {
            _session = new SessionState(_authentication);
            _shell = new ShellViewModel(_session, () => _notifications.Add("error"), () => _notifications.Add("loading"));
        }

        public void Dispose() => _session.Dispose();

        [Fact]
        public void SetErrorShowsTheMessageAndNotifiesOnlyWhenItChanges()
        {
            _shell.SetError(new InvalidOperationException("Something failed."));
            _shell.SetError(new InvalidOperationException("Something failed."));

            Assert.True(_shell.HasError);
            Assert.Equal("Something failed.", _shell.ErrorMessage);
            Assert.Equal(new[] { "error" }, _notifications);
        }

        [Fact]
        public void WhitespaceEngineMessageIsStoredButIsNotAnError()
        {
            _shell.SetErrorMessage("   ");

            Assert.False(_shell.HasError);
            Assert.Equal("   ", _shell.ErrorMessage);
        }

        [Fact]
        public void ClearErrorRemovesTheMessage()
        {
            _shell.SetErrorMessage("Decoder failed.");

            _shell.ClearError();

            Assert.False(_shell.HasError);
            Assert.Equal(string.Empty, _shell.ErrorMessage);
        }

        [Fact]
        public async Task BusyIndicatorIsOnWhileTheOperationRuns()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var run = _shell.RunAsync(
                _ => gate.Task.WaitAsync(TestContext.Current.CancellationToken),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(_shell.IsLoading);
            Assert.True(_shell.IsBusy);

            gate.SetResult();
            await run;

            Assert.False(_shell.IsBusy);
            Assert.Equal(new[] { "loading", "loading" }, _notifications);
        }

        [Fact]
        public async Task OverlappingOperationsKeepTheIndicatorUntilTheLastOneFinishes()
        {
            var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstRun = _shell.RunAsync(
                _ => first.Task.WaitAsync(TestContext.Current.CancellationToken),
                cancellationToken: TestContext.Current.CancellationToken);
            var secondRun = _shell.RunAsync(
                _ => second.Task.WaitAsync(TestContext.Current.CancellationToken),
                cancellationToken: TestContext.Current.CancellationToken);

            first.SetResult();
            await firstRun;

            Assert.True(_shell.IsBusy);

            second.SetResult();
            await secondRun;

            Assert.False(_shell.IsBusy);
        }

        [Fact]
        public async Task QuickOperationIsBusyWithoutShowingTheLoadingIndicator()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var run = _shell.RunAsync(
                _ => gate.Task.WaitAsync(TestContext.Current.CancellationToken),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(_shell.IsBusy);
            Assert.False(_shell.ShowsLoadingIndicator);

            gate.SetResult();
            await run;
        }

        [Fact]
        public async Task PageLoadShowsTheLoadingIndicatorUntilItFinishes()
        {
            var pageLoad = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var quickAction = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var pageRun = _shell.RunAsync(
                _ => pageLoad.Task.WaitAsync(TestContext.Current.CancellationToken),
                showIndicator: true,
                TestContext.Current.CancellationToken);
            var quickRun = _shell.RunAsync(
                _ => quickAction.Task.WaitAsync(TestContext.Current.CancellationToken),
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(_shell.ShowsLoadingIndicator);

            pageLoad.SetResult();
            await pageRun;

            Assert.False(_shell.ShowsLoadingIndicator);
            Assert.True(_shell.IsBusy);

            quickAction.SetResult();
            await quickRun;
        }

        [Fact]
        public async Task FailureIsShownAndClearedByTheNextOperation()
        {
            await _shell.RunAsync(
                _ => throw new InvalidOperationException("The library could not be loaded."),
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal("The library could not be loaded.", _shell.ErrorMessage);
            Assert.False(_shell.IsBusy);

            await _shell.RunAsync(_ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken);

            Assert.False(_shell.HasError);
        }

        [Fact]
        public async Task CancelledOperationIsSilentAndStillClearsTheIndicator()
        {
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await _shell.RunAsync(token => Task.Delay(Timeout.Infinite, token), cancellation.Token);

            Assert.False(_shell.HasError);
            Assert.False(_shell.IsBusy);
        }

        [Fact]
        public async Task FailureFromAPreviousAccountIsNotShown()
        {
            await _shell.RunAsync(_ =>
            {
                _authentication.SetUser(new AuthenticatedUser("next-owner", "Next"));
                throw new InvalidOperationException("Stale account failure.");
            }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.False(_shell.HasError);
            Assert.Equal(string.Empty, _shell.ErrorMessage);
        }
    }
}
