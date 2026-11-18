using Avalonia.Threading;
using Native.Core.Services.Ui;

namespace Native.Shell.Services
{
    public sealed class AvaloniaUiDispatcher : IUiDispatcher
    {
        public void Post(Action action)
        {
            if (Dispatcher.UIThread.CheckAccess())
                action();
            else
                Dispatcher.UIThread.Post(action);
        }
    }
}
