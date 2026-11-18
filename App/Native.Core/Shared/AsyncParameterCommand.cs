using System.Windows.Input;

namespace Native.Core.Shared
{
    public sealed class AsyncParameterCommand<T>(Func<T, Task> execute, Func<T, bool>? canExecute) : ICommand
    {
        private readonly Func<T, Task> _execute = execute;

        private readonly Func<T, bool>? _canExecute = canExecute;

        private bool _isExecuting;

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) =>
            !_isExecuting
            && parameter is T value
            && (_canExecute?.Invoke(value) ?? true);

        public async void Execute(object? parameter)
        {
            if (parameter is not T value || !CanExecute(parameter))
                return;

            _isExecuting = true;
            NotifyCanExecuteChanged();
            try
            {
                await _execute(value);
            }
            finally
            {
                _isExecuting = false;
                NotifyCanExecuteChanged();
            }
        }

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
