using Musify.Native.Core.Api;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.Pages.Admin
{
    // The administration area. Every page loads only while it is shown, and only for an administrator.
    public sealed class AdminViewModel
    {
        public AdminViewModel(
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            TimeProvider time,
            INavigationService navigation,
            LibraryViewModel library)
        {
            var actions = new AdminCatalogActions(library, api);
            var parts = new AdminEditorParts(api, session, background, time);
            Overview = new AdminOverviewViewModel(api, session, background, navigation);
            Songs = new AdminSongsViewModel(api, session, background, time, actions);
            Playlists = new AdminPlaylistsViewModel(api, session, background, time, actions, parts);
            Albums = new AdminAlbumsViewModel(api, session, background, time, actions, parts);
            Users = new AdminUsersViewModel(api, session, background, time);
            Activity = new AdminActivityViewModel(api, session, background, time);
        }

        public AdminOverviewViewModel Overview { get; }

        public AdminSongsViewModel Songs { get; }

        public AdminPlaylistsViewModel Playlists { get; }

        public AdminAlbumsViewModel Albums { get; }

        public AdminUsersViewModel Users { get; }

        public AdminActivityViewModel Activity { get; }
    }
}
