using Avalonia.Threading;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Shell.Services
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
