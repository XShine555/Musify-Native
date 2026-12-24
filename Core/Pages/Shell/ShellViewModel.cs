using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed class ShellViewModel : ObservableObject, IErrorReporter, ILoadingScope
    {
        readonly SessionState _session;

        readonly ILogger<ShellViewModel> _logger;

        int _loadingCount;

        string _errorMessage = string.Empty;

        bool _isLoading;

        public ShellViewModel(SessionState session, ILogger<ShellViewModel> logger)
        {
            _session = session;
            _logger = logger;
        }

        public event Action? ErrorChanged;

        public event Action? LoadingChanged;

        public string ErrorMessage
        {
            get => _errorMessage;
            private set
            {
                if (!SetProperty(ref _errorMessage, value))
                    return;

                OnPropertyChanged(nameof(HasError));
                ErrorChanged?.Invoke();
            }
        }

        public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

        public bool IsLoading
        {
            get => _isLoading;
            private set
            {
                if (!SetProperty(ref _isLoading, value))
                    return;

                LoadingChanged?.Invoke();
            }
        }

        public void Clear() => ErrorMessage = string.Empty;

        public void Report(Exception exception)
        {
            _logger.LogError(exception, "A failure was reported to the user.");
            ErrorMessage = UserFacingError.Describe(exception);
        }

        public void Record(Exception exception, string operation) =>
            _logger.LogError(exception, "The operation {Operation} failed.", operation);

        public void ReportMessage(string message) => ErrorMessage = message;

        public async Task<OperationOutcome> RunAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            var generation = _session.Generation;

            var operationDepth = Interlocked.Increment(ref _loadingCount);
            if (operationDepth == 1)
                Clear();

            IsLoading = true;
            try
            {
                await operation(cancellationToken);

                return OperationOutcome.Succeeded;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogDebug("A loading operation was cancelled.");

                return OperationOutcome.Cancelled;
            }
            catch (Exception exception)
            {
                if (generation != _session.Generation)
                {
                    _logger.LogDebug(exception, "A loading operation failed after the account changed.");

                    return OperationOutcome.Cancelled;
                }

                Report(exception);

                return OperationOutcome.Failed(exception);
            }
            finally
            {
                IsLoading = Interlocked.Decrement(ref _loadingCount) > 0;
            }
        }
    }
}
