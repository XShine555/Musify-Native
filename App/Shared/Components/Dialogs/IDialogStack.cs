using Avalonia.Controls;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Shared.Components.Dialogs
{
    public interface IDialogStack
    {
        void Show(Control content, IDismissibleOverlay overlay, DialogSize size);

        void Close(Control content);
    }
}
