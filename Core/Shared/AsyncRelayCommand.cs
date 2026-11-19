using System.Windows.Input;

namespace Musify.Native.Core.Shared
{
    public sealed class AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute) : ICommand
    {
        readonly Func<Task> _execute = execute;

        readonly Func<bool>? _canExecute = canExecute;

        bool _isExecuting;

        public event EventHandler? CanExecuteChanged;

        public bool IsExecuting => _isExecuting;

        public bool CanExecute(object? parameter) => !_isExecuting && (_canExecute?.Invoke() ?? true);

        public void Execute(object? parameter)
        {
            if (!CanExecute(parameter))
            {
                return;
            }

            EventTask.RunTraced(nameof(AsyncRelayCommand), ExecuteGuardedAsync);
        }

        public Task ExecuteAsync() => _execute();

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        async Task ExecuteGuardedAsync()
        {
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
    }
}
