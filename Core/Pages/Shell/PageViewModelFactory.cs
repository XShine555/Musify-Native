using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Admin;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Shell
{
    // Owns the view models of the pages and, because it knows the page that is open, decides whether the user may
    // leave it: an upload in progress or a track being saved keeps its page, and the administration area needs an
    // administrator.
    public sealed class PageViewModelFactory : IPageViewModels, INavigationGuard
    {
        readonly INavigationService _navigation;

        readonly AccountViewModel _account;

        readonly IErrorReporter _errors;

        readonly MusifyViewModel _viewModel;

        readonly LibraryViewModel _library;

        readonly HomeViewModel _home;

        readonly SearchViewModel _search;

        readonly ViewedProfileViewModel _profile;

        readonly AdminViewModel _admin;

        readonly ShellLayoutViewModel _layout;

        UploadViewModel? _upload;

        public PageViewModelFactory(
            INavigationService navigation,
            AccountViewModel account,
            IErrorReporter errors,
            MusifyViewModel viewModel,
            LibraryViewModel library,
            HomeViewModel home,
            SearchViewModel search,
            ViewedProfileViewModel profile,
            AdminViewModel admin,
            ShellLayoutViewModel layout)
        {
            _navigation = navigation;
            _account = account;
            _errors = errors;
            _viewModel = viewModel;
            _library = library;
            _home = home;
            _search = search;
            _profile = profile;
            _admin = admin;
            _layout = layout;

            navigation.AddGuard(this);
        }

        public object Create(NativeRoute route)
        {
            // Only the upload page that is shown can have an upload in progress.
            _upload = null;
            _layout.ObserveUploadBatch(null);

            if (route == NativeRoute.Upload)
            {
                _upload = new UploadViewModel(_library, _errors);
                _layout.ObserveUploadBatch(_upload.Batch);

                return _upload;
            }

            return route switch
            {
                NativeRoute.Home => _home,
                NativeRoute.Search => _viewModel,
                NativeRoute.Albums => _viewModel,
                NativeRoute.Favorites => _viewModel,
                NativeRoute.Music => _viewModel,
                NativeRoute.Queue => _viewModel,
                NativeRoute.Library => _library,
                NativeRoute.AlbumEditor => _library,
                NativeRoute.PlaylistEditor => _library,
                NativeRoute.TrackEditor => _library,
                NativeRoute.Collection => new CollectionDetailViewModel(_library, _search.Tracks),
                NativeRoute.UserProfile => new UserProfilePageViewModel(_profile),
                NativeRoute.AdminOverview => _admin.Overview,
                NativeRoute.AdminSongs => _admin.Songs,
                NativeRoute.AdminPlaylists => _admin.Playlists,
                NativeRoute.AdminAlbums => _admin.Albums,
                NativeRoute.AdminUsers => _admin.Users,
                NativeRoute.AdminActivity => _admin.Activity,
                _ => throw new ArgumentOutOfRangeException(nameof(route), route, "The route has no page.")
            };
        }

        public bool CanNavigate(NativeRoute route)
        {
            // The administration area is only shown to administrators; the API authorizes every request on its own.
            if (route.IsAdministration() && !_account.IsAdministrator)
                return false;

            if (!_account.IsSignedIn)
                return true;

            return !IsUploading() && !IsSavingTrack();
        }

        bool IsUploading() => _navigation.CurrentRoute == NativeRoute.Upload && _upload?.Batch.IsBusy == true;

        bool IsSavingTrack() => _navigation.CurrentRoute == NativeRoute.TrackEditor && _library.Editor.Track.IsSaving;
    }
}
