using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public interface IAdminDeletionHost : INotifyPropertyChanged
    {
        AdminActionState Action { get; }

        AdminDeletionViewModel? Deletion { get; }

        IRelayCommand CancelDeleteCommand { get; }

        IAsyncRelayCommand ConfirmDeleteCommand { get; }
    }
}
