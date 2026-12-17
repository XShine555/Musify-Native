using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Users
{
    public sealed class AdminUsersViewModel(
        IMusifyApi api,
        SessionState session,
        BackgroundWork background,
        TimeProvider time,
        IErrorReporter errors)
        : AdminListViewModel<AdminUserRow>(session, background, time, errors, "Load administration users")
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
