using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    // A list whose items an administrator can delete, so one confirmation view serves songs, playlists and albums.
    public interface IAdminDeletionHost : INotifyPropertyChanged
    {
        AdminActionState Action { get; }

        AdminDeletionViewModel? Deletion { get; }

        IRelayCommand CancelDeleteCommand { get; }

        IAsyncRelayCommand ConfirmDeleteCommand { get; }
    }
}
