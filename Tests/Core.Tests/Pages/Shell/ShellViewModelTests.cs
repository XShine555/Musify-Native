using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class ShellViewModelTests : IDisposable
    {
        readonly TestAuthentication _authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));

        readonly SessionState _session;

        readonly List<string> _notifications = [];

        readonly RecordingLogger<ShellViewModel> _logger = new RecordingLogger<ShellViewModel>();

        readonly ShellViewModel _shell;

        public ShellViewModelTests()
        {
            _session = new SessionState(_authentication, NullLogger<SessionState>.Instance);
            _shell = new ShellViewModel(_session, _logger);
            _shell.ErrorChanged += () => _notifications.Add("error");
            _shell.LoadingChanged += () => _notifications.Add("loading");
        }

        public void Dispose() => _session.Dispose();

        [Fact]
        public void ReportShowsTheMessageAndNotifiesOnlyWhenItChanges()
        {
            _shell.Report(new UserMessageException("Something failed."));
            _shell.Report(new UserMessageException("Something failed."));

            Assert.True(_shell.HasError);
            Assert.Equal("Something failed.", _shell.ErrorMessage);
            Assert.Equal(new[] { "error" }, _notifications);
        }

        [Fact]
        public void ReportNeverShowsTheDiagnosticMessageOfAnException()
        {
            _shell.Report(new InvalidOperationException("Connection to db.internal:5432 refused."));

            Assert.Equal(UiText.UnexpectedError, _shell.ErrorMessage);
        }

        [Fact]
        public void ReportLogsTheExceptionBeforeShowingAMappedMessage()
        {
            var failure = new InvalidOperationException("Connection to db.internal:5432 refused.");

            _shell.Report(failure);

            var entry = Assert.Single(_logger.Entries, logged => logged.Level == LogLevel.Error);
            Assert.Same(failure, entry.Exception);
        }

        [Fact]
        public void RecordLogsTheOperationWithoutChangingWhatThePageShows()
        {
            var failure = new HttpRequestException("socket closed");

            _shell.Record(failure, "Load notifications");

            var entry = Assert.Single(_logger.Entries, logged => logged.Level == LogLevel.Error);
            Assert.Same(failure, entry.Exception);
            Assert.Contains("Load notifications", entry.Message, StringComparison.Ordinal);
            Assert.False(_shell.HasError);
            Assert.Empty(_notifications);
        }

        [Fact]
        public void WhitespaceEngineMessageIsStoredButIsNotAnError()
        {
            _shell.ReportMessage("   ");

            Assert.False(_shell.HasError);
            Assert.Equal("   ", _shell.ErrorMessage);
        }

        [Fact]
        public void ClearRemovesTheMessage()
        {
            _shell.ReportMessage("Decoder failed.");

            _shell.Clear();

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
            Assert.True(_shell.IsLoading);

            gate.SetResult();
            await run;

            Assert.False(_shell.IsLoading);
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

            Assert.True(_shell.IsLoading);

            second.SetResult();
            await secondRun;

            Assert.False(_shell.IsLoading);
        }

        [Fact]
        public async Task FailureIsShownAndClearedByTheNextOperation()
        {
            await _shell.RunAsync(
                _ => throw new UserMessageException("The library could not be loaded."),
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal("The library could not be loaded.", _shell.ErrorMessage);
            Assert.False(_shell.IsLoading);

            await _shell.RunAsync(_ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken);

            Assert.False(_shell.HasError);
        }

        [Fact]
        public async Task FailureIsLoggedWithItsExceptionAndShownAsAMappedMessage()
        {
            var failure = new HttpRequestException("socket closed by 10.0.0.7");

            await _shell.RunAsync(_ => throw failure, cancellationToken: TestContext.Current.CancellationToken);

            var entry = Assert.Single(_logger.Entries, logged => logged.Level == LogLevel.Error);
            Assert.Same(failure, entry.Exception);
            Assert.Equal(UiText.ServiceUnreachable, _shell.ErrorMessage);
        }

        [Fact]
        public async Task CancelledOperationIsSilentAndStillClearsTheIndicator()
        {
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await _shell.RunAsync(token => Task.Delay(Timeout.Infinite, token), cancellation.Token);

            Assert.False(_shell.HasError);
            Assert.False(_shell.IsLoading);
            Assert.DoesNotContain(_logger.Entries, logged => logged.Level == LogLevel.Error);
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
