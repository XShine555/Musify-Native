using Avalonia.Controls;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Shell.Services
{
    public sealed class AvaloniaDialogService(ContentControl host, IUiDispatcher dispatcher, IDialogBackdrop backdrop)
        : IDialogService, IDisposable
    {
        TaskCompletionSource<bool>? _pending;

        bool _isDisposed;

        public async Task<bool> ConfirmAsync(string message, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested || _isDisposed || host.Content != null)
                return false;

            var confirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var panel = new ConfirmationPanel { Message = message };
            panel.Confirmed += (_, _) => Close(confirmation, isConfirmed: true);
            panel.Cancelled += (_, _) => Close(confirmation, isConfirmed: false);

            _pending = confirmation;
            host.Content = panel;
            host.IsVisible = true;
            backdrop.SetDialogBackgroundState(isOpen: true);
            panel.IsOpen = true;

            await using var registration = cancellationToken.Register(
                () => dispatcher.Post(() => Close(confirmation, isConfirmed: false)));

            return await confirmation.Task;
        }

        public void Dispose()
        {
            _isDisposed = true;
            if (_pending != null)
                Close(_pending, isConfirmed: false);
        }

        void Close(TaskCompletionSource<bool> confirmation, bool isConfirmed)
        {
            if (!confirmation.TrySetResult(isConfirmed))
                return;

            _pending = null;
            host.Content = null;
            host.IsVisible = false;
            backdrop.SetDialogBackgroundState(isOpen: false);
        }
    }
}
