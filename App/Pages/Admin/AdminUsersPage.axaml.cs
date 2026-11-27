using Musify.Native.Core.Pages.Admin;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Admin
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
