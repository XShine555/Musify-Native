using Musify.Native.Core.Api;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.Pages.Admin
{
    // Creates the parts an administration editor loads on its own: the owner picker and the collection songs.
    public sealed class AdminEditorParts(IMusifyApi api, SessionState session, BackgroundWork background, TimeProvider time)
    {
        public AdminUserPickerViewModel CreateOwnerPicker(AdminUserSelection selection) =>
            new AdminUserPickerViewModel(api, session, background, time, selection);

        public AdminCollectionSongsViewModel CreateCollectionSongs(AdminCollectionKind kind, Guid collectionId) =>
            new AdminCollectionSongsViewModel(api, session, background, time, kind, collectionId);
    }
}
