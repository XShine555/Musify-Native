using System.Windows.Input;

namespace Musify.Native.Core.Shared
{
    public sealed class AsyncParameterCommand<T>(Func<T, Task> execute, Func<T, bool>? canExecute) : ICommand
    {
        readonly Func<T, Task> _execute = execute;

        readonly Func<T, bool>? _canExecute = canExecute;

        bool _isExecuting;

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) =>
            !_isExecuting
            && parameter is T value
            && (_canExecute?.Invoke(value) ?? true);

        public void Execute(object? parameter)
        {
            if (parameter is not T value || !CanExecute(parameter))
                return;

            EventTask.RunTraced(nameof(AsyncParameterCommand<T>), () => ExecuteGuardedAsync(value));
        }

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        async Task ExecuteGuardedAsync(T value)
        {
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
    }
}
