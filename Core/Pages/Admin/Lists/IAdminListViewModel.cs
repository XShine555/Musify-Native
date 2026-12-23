using CommunityToolkit.Mvvm.Input;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public interface IAdminListViewModel
    {
        IAsyncRelayCommand RetryCommand { get; }

        void Activate();

        void Deactivate();

        void RequestNextPage();
    }
}
