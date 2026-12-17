using Musify.Native.Core.Api;
using Musify.Native.Core.Pages.Admin.Users;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Editing
{
    // Creates the pieces an administration editor loads on its own: the owner picker and the collection songs.
    public sealed class AdminEditorFactory(IMusifyApi api, SessionState session, BackgroundWork background, TimeProvider time)
    {
        public AdminUserPickerViewModel CreateOwnerPicker(AdminUserSelection selection) =>
            new AdminUserPickerViewModel(api, session, background, time, selection);

        public AdminCollectionSongsViewModel CreateCollectionSongs(AdminCollectionKind kind, Guid collectionId) =>
            new AdminCollectionSongsViewModel(api, session, background, time, kind, collectionId);
    }
}
