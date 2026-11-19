using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    /// <summary>
    /// The full application view-model graph wired to a <see cref="LibraryServer"/>. Signed in as the owner by default;
    /// pass <c>signedIn: false</c> for the anonymous graph. Everything runs in memory with no UI thread.
    /// </summary>
    public sealed class ViewModelHost : IAsyncDisposable
    {
        public ViewModelHost(LibraryServer server, bool signedIn, RemoteQueueClient? remoteQueue,
            RecordingMediaPlayback? playback, IUiDispatcher? dispatcher)
        {
            Server = server;
            Authentication = new TestAuthentication(
                signedIn ? new AuthenticatedUser(LibraryServer.OwnerId, "Owner") : null);

            Http = new HttpClient(server);
            Api = new MusifyApiClient(Http, new MusifyApiOptions(new Uri("https://musify.test/api/")), Authentication);
            Playback = playback ?? new RecordingMediaPlayback();
            Navigation = new NavigationService();

            Composition = new MusifyTestComposition(Api, Playback, Authentication, remoteQueue, dispatcher, Navigation);
        }

        public LibraryServer Server { get; }

        public TestAuthentication Authentication { get; }

        public HttpClient Http { get; }

        public MusifyApiClient Api { get; }

        public RecordingMediaPlayback Playback { get; }

        public NavigationService Navigation { get; }

        public MusifyTestComposition Composition { get; }

        public MusifyViewModel ViewModel => Composition.ViewModel;

        public Task InitializeAsync() =>
            ViewModel.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);

        public async ValueTask DisposeAsync()
        {
            await Composition.DisposeAsync();
            Http.Dispose();
        }
    }
}
