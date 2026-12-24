using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public interface IAdminCatalogDialogState : INotifyPropertyChanged, IDismissibleOverlay
    {
        AdminActionState Action { get; }

        bool HasEditor { get; }

        AdminDeletionViewModel? Deletion { get; }

        IRelayCommand CancelDeleteCommand { get; }

        IAsyncRelayCommand ConfirmDeleteCommand { get; }
    }
}
