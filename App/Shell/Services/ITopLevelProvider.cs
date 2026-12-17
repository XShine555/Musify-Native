using Avalonia.Controls;

namespace Musify.Native.Shell.Services
{
    public interface ITopLevelProvider
    {
        TopLevel? GetTopLevel();
    }
}
