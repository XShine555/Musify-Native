using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Users;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Editing
{
    public sealed class AdminEditorFactory(
        IMusifyApi api,
        SessionState session,
        BackgroundWork background,
        TimeProvider time,
        IErrorReporter errors)
    {
        public AdminUserPickerViewModel CreateUserPicker(AdminUserSelection selection) =>
            new AdminUserPickerViewModel(api, session, background, time, errors, selection);

        public AdminContributorPickerViewModel CreateContributorPicker(AdminTrack track) =>
            new AdminContributorPickerViewModel(api, session, background, time, errors, track);

        public AdminCollectionSongsViewModel CreateCollectionSongs(AdminCollectionKind kind, Guid collectionId) =>
            new AdminCollectionSongsViewModel(api, session, background, time, errors, kind, collectionId);
    }
}
