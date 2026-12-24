using Musify.Native.Core.Pages.Admin;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Notifications;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.ViewModels
{
    public sealed class MusifyViewModel(
        BackgroundWork background,
        ShellViewModel shell,
        ErrorNoticeViewModel errorNotice,
        ConnectivityViewModel connectivity,
        ShellLayoutViewModel layout,
        AccountViewModel account,
        SessionCoordinator session,
        PlayBackCoordinator playBack,
        NowPlayingViewModel nowPlaying,
        LibraryViewModel library,
        LibraryEdits edits,
        CollectionBrowser browser,
        PlaylistEditorViewModel playlistEditor,
        ViewedProfileViewModel profile,
        AdminViewModel admin,
        MusicMenuViewModel musicMenu,
        SearchViewModel search,
        SearchDebouncerFactory debouncers,
        NotificationsViewModel notifications)
    {
        public BackgroundWork Background { get; } = background;

        public ShellViewModel Shell { get; } = shell;

        public ErrorNoticeViewModel ErrorNotice { get; } = errorNotice;

        public ConnectivityViewModel Connectivity { get; } = connectivity;

        public ShellLayoutViewModel Layout { get; } = layout;

        public AccountViewModel Account { get; } = account;

        public SessionCoordinator Session { get; } = session;

        public PlayBackCoordinator PlayBack { get; } = playBack;

        public NowPlayingViewModel NowPlaying { get; } = nowPlaying;

        public PlayerViewModel Player => NowPlaying.Player;

        public LibraryViewModel Library { get; } = library;

        public LibraryEdits Edits { get; } = edits;

        public CollectionBrowser Browser { get; } = browser;

        public PlaylistEditorViewModel PlaylistEditor { get; } = playlistEditor;

        public ViewedProfileViewModel Profile { get; } = profile;

        public AdminViewModel Admin { get; } = admin;

        public MusicMenuViewModel MusicMenu { get; } = musicMenu;

        public SearchViewModel Search { get; } = search;

        public SearchDebouncerFactory Debouncers { get; } = debouncers;

        public NotificationsViewModel Notifications { get; } = notifications;
    }
}
