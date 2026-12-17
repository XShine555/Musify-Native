using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Admin.Activity;
using Musify.Native.Core.Pages.Admin.Albums;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Admin.Overview;
using Musify.Native.Core.Pages.Admin.Playlists;
using Musify.Native.Core.Pages.Admin.Songs;
using Musify.Native.Core.Pages.Admin.Users;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Session;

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
            IErrorReporter errors,
            LibraryViewModel library)
        {
            var actions = new AdminCatalogActions(library, api);
            var editors = new AdminEditorFactory(api, session, background, time);
            Overview = new AdminOverviewViewModel(api, session, background, navigation, errors);
            Songs = new AdminSongsViewModel(api, session, background, time, errors, actions);
            Playlists = new AdminPlaylistsViewModel(api, session, background, time, errors, actions, editors);
            Albums = new AdminAlbumsViewModel(api, session, background, time, errors, actions, editors);
            Users = new AdminUsersViewModel(api, session, background, time, errors);
            Activity = new AdminActivityViewModel(api, session, background, time, errors);
        }

        public AdminOverviewViewModel Overview { get; }

        public AdminSongsViewModel Songs { get; }

        public AdminPlaylistsViewModel Playlists { get; }

        public AdminAlbumsViewModel Albums { get; }

        public AdminUsersViewModel Users { get; }

        public AdminActivityViewModel Activity { get; }
    }
}
