using Avalonia.Controls;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Shared.Components.Dialogs
{
    public sealed class DialogStack(Panel host) : IDialogStack, IDismissibleOverlay
    {
        readonly List<DialogLayer> _layers = [];

        public event Action? Changed;

        public bool IsOpen => _layers.Count > 0;

        public Control? Top => _layers.LastOrDefault()?.Content;

        public bool CoversPhoneScreen => _layers.Any(layer => layer.Size == DialogSize.FullPageOnPhone);

        public void Show(Control content, IDismissibleOverlay overlay, DialogSize size)
        {
            if (_layers.Any(layer => layer.Content == content))
                return;

            _layers.Add(new DialogLayer(content, overlay, size));
            host.Children.Add(content);
            Changed?.Invoke();
        }

        public void Close(Control content)
        {
            if (_layers.RemoveAll(layer => layer.Content == content) == 0)
                return;

            host.Children.Remove(content);
            Changed?.Invoke();
        }

        public bool TryDismiss()
        {
            if (!IsOpen)
                return false;

            _layers[^1].Overlay.TryDismiss();

            return true;
        }
    }
}
