using Avalonia.Input;
using Musify.Native.Core.Pages.Admin.Playlists;
using Musify.Native.Pages.Admin.Common;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Admin.Playlists
{
    public partial class AdminPlaylistsPage : View<AdminPlaylistsViewModel>
    {
        public AdminPlaylistsPage()
        {
            InitializeComponent();
            AdminListPaging.Attach(this, ListScroll);
        }

        void OnRowTapped(object? sender, TappedEventArgs eventArgs)
        {
            var row = AdminRowTap.FindRow<AdminPlaylistRow>(sender, eventArgs);
            if (row != null)
                ViewModel?.OpenCommand.Execute(row);
        }
    }
}
