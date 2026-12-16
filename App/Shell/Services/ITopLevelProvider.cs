using Avalonia.Controls;

namespace Musify.Native.Shell.Services
{
    // The window or activity the shell is shown in, once it is attached; platform pickers open over it.
    public interface ITopLevelProvider
    {
        TopLevel? GetTopLevel();
    }
}
