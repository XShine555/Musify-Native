using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Activity
{
    public sealed class AdminActivityViewModel(
        IMusifyApi api,
        SessionState session,
        BackgroundWork background,
        TimeProvider time,
        IErrorReporter errors)
        : AdminListViewModel<AdminActivityItem>(session, background, time, errors, "Load administration activity")
    {
        protected override async Task<AdminRowPage<AdminActivityItem>> ReadPageAsync(
            int pageNumber,
            CancellationToken cancellationToken)
        {
            var page = await api.Admin.GetActivityAsync(Search, pageNumber, PageSize, cancellationToken);
            return new AdminRowPage<AdminActivityItem>(AdminActivityItem.CreateAll(page.Items), page.HasNextPage);
        }
    }
}
