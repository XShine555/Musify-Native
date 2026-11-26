using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed class ShellViewModel : ObservableObject
    {
        readonly SessionState _session;

        readonly Action _errorChanged;

        readonly Action _loadingChanged;

        int _loadingCount;

        int _indicatorCount;

        bool _showsLoadingIndicator;

        string _errorMessage = string.Empty;

        bool _isLoading;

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

        // Only operations that load page content show the shell indicator; quick actions
        // (playback, saves, follows, searches with their own indicator) keep IsLoading only.
        public bool ShowsLoadingIndicator
        {
            get => _showsLoadingIndicator;
            private set
            {
                if (SetProperty(ref _showsLoadingIndicator, value))
                    _loadingChanged();
            }
        }

        public void ClearError() => ErrorMessage = string.Empty;

        public void SetError(Exception exception) => ErrorMessage = exception.Message;

        public void SetErrorMessage(string message) => ErrorMessage = message;

        public Task RunAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            RunAsync(action, showIndicator: false, cancellationToken);

        public async Task RunAsync(Func<CancellationToken, Task> action, bool showIndicator,
            CancellationToken cancellationToken)
        {
            var generation = _session.Generation;
            using var operationCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var token = operationCancellation.Token;

            var operationDepth = Interlocked.Increment(ref _loadingCount);
            if (operationDepth == 1)
                ClearError();

            IsLoading = true;
            if (showIndicator)
            {
                Interlocked.Increment(ref _indicatorCount);
                ShowsLoadingIndicator = true;
            }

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
                if (showIndicator)
                    ShowsLoadingIndicator = Interlocked.Decrement(ref _indicatorCount) > 0;
                IsLoading = Interlocked.Decrement(ref _loadingCount) > 0;
            }
        }
    }
}
