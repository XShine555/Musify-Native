using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Shell.Services
{
    public sealed class AvaloniaDialogService(IDialogStack dialogs, IUiDispatcher dispatcher)
        : IDialogService, INavigationGuard, IDisposable
    {
        ConfirmationPanel? _pending;

        bool _isDisposed;

        public bool CanNavigate(NativeRoute route) => _pending == null;

        public async Task<bool> ConfirmAsync(string message, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested || _isDisposed || _pending != null)
                return false;

            var confirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var panel = new ConfirmationPanel { Message = message };
            panel.Confirmed += (_, _) => Close(panel, confirmation, isConfirmed: true);
            panel.Cancelled += (_, _) => Close(panel, confirmation, isConfirmed: false);

            _pending = panel;
            dialogs.Show(panel, panel, DialogSize.Card);
            panel.IsOpen = true;

            await using var registration = cancellationToken.Register(
                () => dispatcher.Post(() => Close(panel, confirmation, isConfirmed: false)));

            return await confirmation.Task;
        }

        public void Dispose()
        {
            _isDisposed = true;
            _pending?.Cancel();
        }

        void Close(ConfirmationPanel panel, TaskCompletionSource<bool> confirmation, bool isConfirmed)
        {
            if (!confirmation.TrySetResult(isConfirmed))
                return;

            _pending = null;
            dialogs.Close(panel);
        }
    }
}
