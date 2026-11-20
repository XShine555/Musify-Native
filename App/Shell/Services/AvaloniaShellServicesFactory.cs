using Avalonia.Controls;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Shell.Services
{
    public sealed class AvaloniaShellServicesFactory(IUiDispatcher uiDispatcher) : IShellServicesFactory
    {
        public ShellServices Create(MainView view)
        {
            var dialogService = new AvaloniaDialogService(view.DialogHost, uiDispatcher, view.SetDialogBackgroundState);
            var filePickerService = new AvaloniaFilePickerService(() => TopLevel.GetTopLevel(view));

            return new ShellServices(dialogService, filePickerService);
        }
    }
}
