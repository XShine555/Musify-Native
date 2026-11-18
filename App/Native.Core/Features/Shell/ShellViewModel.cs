using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.State.Session;

namespace Native.Core.Features.Shell
{
    /// <summary>
    /// Application-wide loading and error state. Every user-facing operation runs through <see cref="RunAsync"/>, so the
    /// shell shows one busy indicator and one error message regardless of which feature started the work.
    /// </summary>
    public sealed class ShellViewModel : ObservableObject
    {
        private readonly SessionState _session;

        private readonly Action _errorChanged;

        private readonly Action _loadingChanged;

        private int _loadingCount;

        private string _errorMessage = string.Empty;

        private bool _isLoading;

        public ShellViewModel(SessionState session, Action errorChanged, Action loadingChanged)
        {
            _session = session;
            _errorChanged = errorChanged;
            _loadingChanged = loadingChanged;
        }

        public string ErrorMessage
        {
            get => _errorMessage;
            private set
            {
                if (!SetProperty(ref _errorMessage, value))
                    return;

                OnPropertyChanged(nameof(HasError));
                _errorChanged();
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

                OnPropertyChanged(nameof(IsBusy));
                _loadingChanged();
            }
        }

        public bool IsBusy => IsLoading;

        public void ClearError() => ErrorMessage = string.Empty;

        public void SetError(Exception exception) => ErrorMessage = exception.Message;

        /// <summary>Shows a message reported by the playback engine (for example a decoder error).</summary>
        public void SetErrorMessage(string message) => ErrorMessage = message;

        /// <summary>Runs an operation with the busy indicator on. Errors are shown unless the account changed meanwhile.</summary>
        public async Task RunAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
        {
            var generation = _session.Generation;
            using var operationCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var token = operationCancellation.Token;

            var operationDepth = Interlocked.Increment(ref _loadingCount);
            if (operationDepth == 1)
                ClearError();

            IsLoading = true;
            try
            {
                await action(token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                if (generation == _session.Generation)
                    SetError(exception);
            }
            finally
            {
                IsLoading = Interlocked.Decrement(ref _loadingCount) > 0;
            }
        }
    }
}
