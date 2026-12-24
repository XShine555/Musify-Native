using Avalonia.Controls;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Shared.Components.Dialogs
{
    public sealed record DialogLayer(Control Content, IDismissibleOverlay Overlay, DialogSize Size);
}
