using Musify.Native.Core.Pages.Admin.Activity;
using Musify.Native.Pages.Admin.Common;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Admin.Activity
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
