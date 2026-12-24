using Musify.Native.Core.Pages.Admin;
using Musify.Native.Core.Pages.Albums;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Favorites;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Music;
using Musify.Native.Core.Pages.Notifications;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed class PageViewModelFactory : IPageViewModels, INavigationGuard
    {
        readonly INavigationService _navigation;

        readonly AccountViewModel _account;

        readonly TrackEditorViewModel _trackEditor;

        readonly ShellLayoutViewModel _layout;

        readonly Func<UploadViewModel> _createUpload;

        readonly Dictionary<NativeRoute, Func<object>> _pages;

        UploadViewModel? _upload;

        public PageViewModelFactory(
            INavigationService navigation,
            AccountViewModel account,
            ShellLayoutViewModel layout,
            HomeViewModel home,
            SearchResultsViewModel results,
            LibraryViewModel library,
            AlbumsViewModel albums,
            FavoritesViewModel favorites,
            MusicLibraryViewModel music,
            NowPlayingViewModel nowPlaying,
            NotificationsViewModel notifications,
            ViewedProfileViewModel profile,
            AdminViewModel admin,
            PlaylistEditorViewModel playlistEditor,
            AlbumEditorViewModel albumEditor,
            TrackEditorViewModel trackEditor,
            Func<CollectionDetailViewModel> createCollectionDetail,
            Func<UploadViewModel> createUpload)
        {
            _navigation = navigation;
            _account = account;
            _trackEditor = trackEditor;
            _layout = layout;
            _createUpload = createUpload;
            _pages = new Dictionary<NativeRoute, Func<object>>
            {
                [NativeRoute.Home] = () => home,
                [NativeRoute.Search] = () => results,
                [NativeRoute.Albums] = () => albums,
                [NativeRoute.Favorites] = () => favorites,
                [NativeRoute.Music] = () => music,
                [NativeRoute.Queue] = () => nowPlaying,
                [NativeRoute.Notifications] = () => notifications,
                [NativeRoute.Library] = () => library,
                [NativeRoute.AlbumEditor] = () => albumEditor,
                [NativeRoute.PlaylistEditor] = () => playlistEditor,
                [NativeRoute.TrackEditor] = () => trackEditor,
                [NativeRoute.Upload] = CreateUpload,
                [NativeRoute.Collection] = createCollectionDetail,
                [NativeRoute.UserProfile] = () => new UserProfilePageViewModel(profile),
                [NativeRoute.AdminOverview] = () => admin.Overview,
                [NativeRoute.AdminSongs] = () => admin.Songs,
                [NativeRoute.AdminPlaylists] = () => admin.Playlists,
                [NativeRoute.AdminAlbums] = () => admin.Albums,
                [NativeRoute.AdminUsers] = () => admin.Users,
                [NativeRoute.AdminActivity] = () => admin.Activity
            };

            navigation.AddGuard(this);
        }

        public object Create(NativeRoute route)
        {
            _upload = null;
            _layout.ObserveUploadBatch(null);

            if (!_pages.TryGetValue(route, out var createPage))
                throw new ArgumentOutOfRangeException(nameof(route), route, "The route has no page.");

            return createPage();
        }

        public bool CanNavigate(NativeRoute route)
        {
            if (route.IsAdministration() && !_account.IsAdministrator)
                return false;

            if (!_account.IsSignedIn)
                return true;

            return !IsUploading() && !IsSavingTrack();
        }

        UploadViewModel CreateUpload()
        {
            _upload = _createUpload();
            _layout.ObserveUploadBatch(_upload.Batch);

            return _upload;
        }

        bool IsUploading() => _navigation.CurrentRoute == NativeRoute.Upload && _upload?.Batch.IsBusy == true;

        bool IsSavingTrack() => _navigation.CurrentRoute == NativeRoute.TrackEditor && _trackEditor.IsSaving;
    }
}
