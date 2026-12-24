using System.ComponentModel;

namespace Musify.Native.Core.Pages.Shell
{
    public interface IPageSubtitle : INotifyPropertyChanged
    {
        string? Subtitle { get; }
    }
}
