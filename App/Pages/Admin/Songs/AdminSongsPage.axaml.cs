using Avalonia.Input;
using Musify.Native.Core.Pages.Admin.Songs;
using Musify.Native.Pages.Admin.Common;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Admin.Songs
{
    public partial class AdminSongsPage : View<AdminSongsViewModel>
    {
        public AdminSongsPage()
        {
            InitializeComponent();
            AdminListPaging.Attach(this, ListScroll);
        }

        void OnRowTapped(object? sender, TappedEventArgs eventArgs)
        {
            var row = AdminRowTap.FindRow<AdminSongRow>(sender, eventArgs);
            if (row != null && row.IsPublished)
                ViewModel?.PlayCommand.Execute(row);
        }
    }
}
