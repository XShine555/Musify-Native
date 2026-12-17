using Musify.Native.Core.Pages.Admin.Users;
using Musify.Native.Pages.Admin.Common;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Admin.Users
{
    public partial class AdminUsersPage : View<AdminUsersViewModel>
    {
        public AdminUsersPage()
        {
            InitializeComponent();
            AdminListPaging.Attach(this, ListScroll);
        }
    }
}
