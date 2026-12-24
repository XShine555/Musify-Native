using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class ViewModelHost : IAsyncDisposable
    {
        public ViewModelHost(LibraryServer server, bool signedIn)
            : this(
                server,
                signedIn,
                new InMemoryRemoteQueue { ResolveTracks = server.ResolvePlayBackTracks },
                playBack: null,
                dispatcher: null)
        {
        }

        public ViewModelHost(LibraryServer server, bool signedIn, IRemoteQueue remoteQueue,
            RecordingMediaPlayBack? playBack, IUiDispatcher? dispatcher)
        {
            Server = server;
            Authentication = new TestAuthentication(
                signedIn ? new AuthenticatedUser(LibraryServer.OwnerId, "Owner") : null);

            Http = new HttpClient(server);
            Api = new MusifyApiClient(
                Http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                Authentication,
                NullLoggerFactory.Instance);
            PlayBack = playBack ?? new RecordingMediaPlayBack();
            Navigation = new NavigationService();

            Composition = new MusifyTestComposition(
                Api,
                PlayBack,
                Authentication,
                remoteQueue,
                dispatcher ?? new ImmediateUiDispatcher(),
                Navigation);
        }

        public LibraryServer Server { get; }

        public TestAuthentication Authentication { get; }

        public HttpClient Http { get; }

        public MusifyApiClient Api { get; }

        public RecordingMediaPlayBack PlayBack { get; }

        public NavigationService Navigation { get; }

        public MusifyTestComposition Composition { get; }

        public FakeTimeProvider Time => Composition.Time;

        public MusifyViewModel ViewModel => Composition.ViewModel;

        public Task InitializeAsync() =>
            ViewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);

        public Task PlaySelectionAsync(params TrackViewModel[] tracks) =>
            ViewModel.PlayBack.StartRemotePlayBackAsync(
                new SelectionPlayBackContext(tracks.Select(track => track.Id).ToArray()),
                new BeginningPlayBackStart(),
                TestContext.Current.CancellationToken);

        public async ValueTask DisposeAsync()
        {
            await Composition.DisposeAsync();
            Http.Dispose();
        }
    }
}
