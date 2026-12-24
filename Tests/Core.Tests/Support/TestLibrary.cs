using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class TestLibrary : IDisposable
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly TrackRowFactory _trackRows;

        public TestLibrary(IMusifyApi api, SessionState session, LibraryStore store)
        {
            _api = api;
            _session = session;
            var rows = new TrackRowRegistry();
            var loading = new DirectLoadingScope();
            var playBack = new InertLibraryPlayBack();
            var sources = new PlayBackSources();
            var likes = new TrackLikes(session, store, loading, rows);
            _trackRows = new TrackRowFactory(api, store, new TrackRowActions(playBack, likes), rows);

            Browser = new CollectionBrowser(
                new CollectionTracksLoader(api, store, _trackRows),
                playBack,
                sources,
                session,
                Navigation,
                loading,
                Errors);
            Catalog = new LibraryCatalog(
                store,
                _trackRows,
                new CollectionRowFactory(api, Browser, new ArtistNameDirectory(session)),
                rows,
                Browser,
                sources,
                session,
                loading,
                new ImmediateUiDispatcher());
            Edits = new LibraryEdits(
                api,
                session,
                store,
                new TrackLibraryService(api, session, store),
                new PlaylistLibraryService(api, session, store),
                new AlbumLibraryService(api, session, store),
                Catalog,
                Browser,
                Navigation,
                Errors,
                loading);
            PlaylistEditor = new PlaylistEditorViewModel(
                Edits,
                Catalog,
                Browser,
                new PlaylistAccess(session, Catalog, Browser),
                new CoAuthorEditorViewModel(api, session, TimeProvider.System, Errors),
                new EditorNavigation(Navigation),
                Navigation,
                session,
                loading,
                Errors);
        }

        public NavigationService Navigation { get; } = new NavigationService();

        public RecordingErrorReporter Errors { get; } = new RecordingErrorReporter();

        public CollectionBrowser Browser { get; }

        public LibraryCatalog Catalog { get; }

        public LibraryEdits Edits { get; }

        public PlaylistEditorViewModel PlaylistEditor { get; }

        public HomeViewModel CreateHome() => new HomeViewModel(
            _api,
            _trackRows,
            Catalog,
            Browser,
            _session,
            new DirectLoadingScope(),
            new PlayBackSources(),
            TimeProvider.System);

        public void Dispose() => Catalog.Dispose();

        public static LibraryStore CreateStore(IMusifyApi api, SessionState session) =>
            new LibraryStore(api, session, NullLogger<LibraryStore>.Instance);
    }
}
