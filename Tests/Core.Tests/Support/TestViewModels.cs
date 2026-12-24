using Microsoft.Extensions.DependencyInjection;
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
using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class TestViewModels(IServiceProvider services)
    {
        public MusifyViewModel Root => Get<MusifyViewModel>();

        public BackgroundWork Background => Get<BackgroundWork>();

        public ShellViewModel Shell => Get<ShellViewModel>();

        public ConnectivityViewModel Connectivity => Get<ConnectivityViewModel>();

        public ShellLayoutViewModel Layout => Get<ShellLayoutViewModel>();

        public AccountViewModel Account => Get<AccountViewModel>();

        public SessionCoordinator Session => Get<SessionCoordinator>();

        public PlayBackCoordinator PlayBack => Get<PlayBackCoordinator>();

        public PlayerViewModel Player => Get<PlayerViewModel>();

        public QueueViewModel Queue => Get<QueueViewModel>();

        public NowPlayingViewModel NowPlaying => Get<NowPlayingViewModel>();

        public LibraryViewModel Library => Get<LibraryViewModel>();

        public LibraryCatalog Catalog => Get<LibraryCatalog>();

        public LibraryEdits Edits => Get<LibraryEdits>();

        public CollectionBrowser Browser => Get<CollectionBrowser>();

        public PlaylistAccess PlaylistAccess => Get<PlaylistAccess>();

        public TrackRowFactory TrackRows => Get<TrackRowFactory>();

        public CollectionRowFactory CollectionRows => Get<CollectionRowFactory>();

        public GenreCatalog Genres => Get<GenreCatalog>();

        public EditorNavigation Editors => Get<EditorNavigation>();

        public PlaylistEditorViewModel PlaylistEditor => Get<PlaylistEditorViewModel>();

        public AlbumEditorViewModel AlbumEditor => Get<AlbumEditorViewModel>();

        public TrackEditorViewModel TrackEditor => Get<TrackEditorViewModel>();

        public MusicMenuViewModel MusicMenu => Get<MusicMenuViewModel>();

        public HomeViewModel Home => Get<HomeViewModel>();

        public SearchViewModel Search => Get<SearchViewModel>();

        public SearchResultsViewModel Results => Get<SearchResultsViewModel>();

        public ViewedProfileViewModel Profile => Get<ViewedProfileViewModel>();

        public FavoritesViewModel Favorites => Get<FavoritesViewModel>();

        public MusicLibraryViewModel Music => Get<MusicLibraryViewModel>();

        public AlbumsViewModel Albums => Get<AlbumsViewModel>();

        public AdminViewModel Admin => Get<AdminViewModel>();

        public NotificationsViewModel Notifications => Get<NotificationsViewModel>();

        public CollectionDetailViewModel CreateCollectionDetail() => Get<CollectionDetailViewModel>();

        public UploadViewModel CreateUpload() => Get<UploadViewModel>();

        T Get<T>() where T : notnull => services.GetRequiredService<T>();
    }
}
