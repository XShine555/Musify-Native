using Musify.Native.Core.Pages.Admin;
using Musify.Native.Core.Pages.Albums;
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
using Musify.Native.Core.Playback;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.Core.ViewModels
{
    // The view models the shell binds to. The container builds each one and owns its lifetime.
    public sealed class MusifyViewModel(
        BackgroundWork background,
        ShellViewModel shell,
        ShellLayoutViewModel layout,
        AccountViewModel account,
        SessionCoordinator session,
        PlaybackCoordinator playback,
        PlayerViewModel player,
        QueueViewModel queue,
        LibraryViewModel library,
        HomeViewModel home,
        SearchViewModel search,
        SearchResultsViewModel results,
        ViewedProfileViewModel profile,
        FavoritesViewModel favorites,
        MusicLibraryViewModel music,
        AlbumsViewModel albums,
        AdminViewModel admin,
        NotificationsViewModel notifications)
    {
        public BackgroundWork Background { get; } = background;

        public ShellViewModel Shell { get; } = shell;

        public ShellLayoutViewModel Layout { get; } = layout;

        public AccountViewModel Account { get; } = account;

        public SessionCoordinator Session { get; } = session;

        public PlaybackCoordinator Playback { get; } = playback;

        public PlayerViewModel Player { get; } = player;

        public QueueViewModel Queue { get; } = queue;

        public LibraryViewModel Library { get; } = library;

        public HomeViewModel Home { get; } = home;

        public SearchViewModel Search { get; } = search;

        public SearchResultsViewModel Results { get; } = results;

        public ViewedProfileViewModel Profile { get; } = profile;

        public FavoritesViewModel Favorites { get; } = favorites;

        public MusicLibraryViewModel Music { get; } = music;

        public AlbumsViewModel Albums { get; } = albums;

        public AdminViewModel Admin { get; } = admin;

        public NotificationsViewModel Notifications { get; } = notifications;
    }
}
