using Musify.Native.Core.Api;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.Pages.Admin
{
    public sealed class AdminUsersViewModel(
        IMusifyApi api,
        SessionState session,
        BackgroundWork background,
        TimeProvider time)
        : AdminListViewModel<AdminUserRow>(session, background, time, "Load administration users")
    {
        protected override async Task<AdminRowPage<AdminUserRow>> ReadPageAsync(
            int pageNumber,
            CancellationToken cancellationToken)
        {
            var page = await api.Admin.GetUsersAsync(Search, pageNumber, PageSize, cancellationToken);
            return new AdminRowPage<AdminUserRow>(page.Items.Select(user => new AdminUserRow(user)).ToArray(), page.HasNextPage);
        }
    }
}
