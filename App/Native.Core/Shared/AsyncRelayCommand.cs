using System.Windows.Input;

namespace Native.Core.Shared
{
    public sealed class AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute) : ICommand
    {
        private readonly Func<Task> _execute = execute;

        private readonly Func<bool>? _canExecute = canExecute;

        private bool _isExecuting;

        public event EventHandler? CanExecuteChanged;

        public bool IsExecuting => _isExecuting;

        public bool CanExecute(object? parameter) => !_isExecuting && (_canExecute?.Invoke() ?? true);

        public async void Execute(object? parameter)
        {
            if (!CanExecute(parameter))
            {
                return;
            }

            _isExecuting = true;
            NotifyCanExecuteChanged();
            try
            {
                await _execute();
            }
            finally
            {
                _isExecuting = false;
                NotifyCanExecuteChanged();
            }
        }

        public Task ExecuteAsync() => _execute();

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
