using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    // A library view model with inert collaborators, for tests that need one as a dependency.
    public static class TestLibrary
    {
        public static LibraryViewModel Create(IMusifyApi api, SessionState session, LibraryStore store)
        {
            var rows = new TrackRowRegistry();
            var loading = new DirectLoadingScope();

            return new LibraryViewModel(
                api,
                session,
                store,
                new TrackLibraryService(api, session, store),
                new PlaylistLibraryService(api, session, store),
                new AlbumLibraryService(api, session, store),
                new ImmediateUiDispatcher(),
                new NavigationService(),
                new InertLibraryPlayBack(),
                new RecordingErrorReporter(),
                loading,
                new ArtistNameDirectory(session),
                rows,
                new TrackLikes(session, store, loading, rows),
                new PlayBackSources(),
                TimeProvider.System);
        }

        public static LibraryStore CreateStore(IMusifyApi api, SessionState session) =>
            new LibraryStore(api, session, NullLogger<LibraryStore>.Instance);
    }
}
