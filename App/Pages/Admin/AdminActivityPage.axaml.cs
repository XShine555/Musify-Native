using Musify.Native.Core.Pages.Admin;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Admin
{
    public partial class AdminActivityPage : View<AdminActivityViewModel>
    {
        public AdminActivityPage()
        {
            InitializeComponent();
            AdminListPaging.Attach(this, ListScroll);
        }
    }
}
