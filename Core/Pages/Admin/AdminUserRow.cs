using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin
{
    public sealed class AdminUserRow(AdminUser user)
    {
        public AdminUser User { get; } = user;

        public string Name => User.Name;

        // Users have no public handle; the account column shows the Zitadel user id, as in the WebApp.
        public string Account => User.Id;

        public string RoleText { get; } = AdminDisplayFormat.Role(user.Role);
    }
}
