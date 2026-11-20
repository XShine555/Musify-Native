using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Shell.Services
{
    public sealed record ShellServices(AvaloniaDialogService DialogService, IFilePickerService FilePickerService);
}
