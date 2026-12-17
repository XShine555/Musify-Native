using Avalonia.Input;
using Musify.Native.Core.Pages.Admin.Albums;
using Musify.Native.Pages.Admin.Common;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Admin.Albums
{
    public partial class AdminAlbumsPage : View<AdminAlbumsViewModel>
    {
        public AdminAlbumsPage()
        {
            InitializeComponent();
            AdminListPaging.Attach(this, ListScroll);
        }

        void OnRowTapped(object? sender, TappedEventArgs eventArgs)
        {
            var row = AdminRowTap.FindRow<AdminAlbumRow>(sender, eventArgs);
            if (row != null)
                ViewModel?.OpenCommand.Execute(row);
        }
    }
}
