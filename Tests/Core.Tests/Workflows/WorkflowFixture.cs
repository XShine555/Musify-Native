using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;
using static Musify.Native.Core.Tests.Workflows.WorkflowResponses;

namespace Musify.Native.Core.Tests.Workflows
{
    public sealed class WorkflowFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            var handler = new WorkflowRoutingHandler();
            using var http = new HttpClient(handler);
            var auth = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            var audio = new TestPlayBack();
            var api = new MusifyApiClient(
                http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                auth,
                NullLoggerFactory.Instance);
            var navigation = new NavigationService();
            var queue = new InMemoryRemoteQueue();
            await using var host = new MusifyTestComposition(
                api,
                audio,
                auth,
                navigation: navigation,
                remoteQueue: queue,
                dispatcher: new ImmediateUiDispatcher());
            var viewModel = host.ViewModel;
            queue.ResolveTracks = _ => viewModel.Search.Tracks
                .Select(row => new PlayBackTrack(row.Id, row.Title, row.ArtistName, row.Track.OwnerUserId, row.Track.Duration))
                .ToArray();
            await viewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(!viewModel.Shell.HasError, "Signed-in initialization completes");
            Check(viewModel.Library.Playlists.Single().TrackCount == 1,
                "Playlist summaries use the API's authoritative song count");
            Check(viewModel.Home.HomePlaylists.Single().TrackCount == 1,
                "Home playlist cards reuse their loaded playlist song count");
            Check(viewModel.Library.MyTracks.Count == 1 && viewModel.Library.MyTracks[0].Track.OwnerUserId == "owner",
                "Management excludes coauthored tracks owned by another user");

            viewModel.Library.Editor.CreateAlbumCommand.Execute(null);
            viewModel.Library.Editor.CancelEditorCommand.Execute(null);

            Check(navigation.CurrentRoute == NativeRoute.Albums,
                "Cancelling album creation returns to the albums page");

            viewModel.Library.Editor.CreatePlaylistCommand.Execute(null);
            viewModel.Library.Editor.CancelEditorCommand.Execute(null);

            Check(navigation.CurrentRoute == NativeRoute.Library,
                "Cancelling playlist creation still returns to the library");
            Check(StatusLabel(TrackAudioStatus.Pending) == "Queued"
                  && StatusLabel(TrackAudioStatus.Processing) == "Processing"
                  && StatusLabel(TrackAudioStatus.Completed) == "Processed"
                  && StatusLabel(TrackAudioStatus.Failed) == "Errors",
                "Track processing labels preserve every API status enum");

            handler.FailAlbumLibrary = true;
            await viewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(viewModel.Shell.HasError && viewModel.Library.MyTracks.Count == 1 && viewModel.Library.Playlists.Count == 1 &&
                  viewModel.Library.FavoriteTracks.Count == 1,
                "One failed library endpoint does not block other signed-in collections");

            handler.FailAlbumLibrary = false;
            await viewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(!viewModel.Shell.HasError, "A successful library retry clears partial-load failures");

            var ownedTrack = viewModel.Library.MyTracks[0];
            ownedTrack.IsAlbumTrackSelected = true;
            var ownedTrackCollectionChanges = 0;
            viewModel.Library.MyTracks.CollectionChanged += (_, _) => ownedTrackCollectionChanges++;
            await viewModel.Search.Tracks[0].ToggleLikeCommand.ExecuteAsync(null);

            Check(ownedTrackCollectionChanges == 0 && viewModel.Library.MyTracks[0].IsAlbumTrackSelected,
                "Like-only library snapshots preserve owned-track row identity and album selection without collection resets");
            Check(viewModel.Search.Tracks[0].IsLiked && viewModel.Home.RecentTracks[0].IsLiked
                  && viewModel.Library.MyTracks[0].IsLiked && viewModel.Search.Tracks[0].IsLiked,
                "Favorite state stays consistent across independent rows");
            Check(viewModel.Library.FavoriteTracks.Count == 1, "Favorite result uses backend state");

            handler.RejectNextSearch = true;
            await viewModel.Search.SearchAsync(TestContext.Current.CancellationToken);

            Check(viewModel.Shell.HasError, "A rejected search surfaces its failure");

            await viewModel.Search.SearchAsync(TestContext.Current.CancellationToken);

            Check(!viewModel.Shell.HasError, "A successful retry clears the previous search failure");

            using var uploadAudio = new MemoryStream([1, 2, 3]);
            using var uploadCover = new MemoryStream([4, 5, 6]);
            var uploading = viewModel.Library.Edits.UploadTrackAsync(
                new TrackUploadRequest(
                    "Pending upload",
                    ["Pop"],
                    false,
                    "png",
                    "image/png",
                    3,
                    uploadCover,
                    "mp3",
                    "audio/mpeg",
                    3,
                    uploadAudio),
                cancellationToken: TestContext.Current.CancellationToken);
            await handler.UploadRequested.Task.WaitAsync(TestContext.Current.CancellationToken);
            await viewModel.Session.SignOutAsync(cancellationToken: TestContext.Current.CancellationToken);
            await uploading.WaitAsync(TimeSpan.FromSeconds(3));

            Check(handler.UploadWasCancelled && viewModel.Library.MyTracks.Count == 0,
                "Sign-out cancels a pending upload before it can create a track");

            auth.SetUser(new AuthenticatedUser("owner", "Owner"));
            await viewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);

            var delayedStream = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            handler.StreamDelay = delayedStream.Task;
            var playTask = viewModel.Search.Tracks[0].PlayCommand.ExecuteAsync(null);
            await handler.StreamRequested.Task.WaitAsync(TestContext.Current.CancellationToken);

            var playBackReset = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnCanExecuteChanged(object? sender, EventArgs eventArgs)
            {
                if (viewModel.Player.CurrentTrack == null && viewModel.Queue.Items.Count == 0)
                    playBackReset.TrySetResult();
            }

            viewModel.Player.PlayPauseCommand.CanExecuteChanged += OnCanExecuteChanged;
            await viewModel.Session.SignOutAsync(cancellationToken: TestContext.Current.CancellationToken);
            delayedStream.SetResult();
            await playTask;
            await playBackReset.Task.WaitAsync(TestContext.Current.CancellationToken);
            viewModel.Player.PlayPauseCommand.CanExecuteChanged -= OnCanExecuteChanged;

            Check(audio.PlayCalls == 0, "Sign-out prevents pending streams from restarting playback");
            Check(viewModel.Library.MyTracks.Count == 0 && viewModel.Library.FavoriteTracks.Count == 0 &&
                  viewModel.Queue.Items.Count == 0 && viewModel.Player.CurrentTrack == null,
                "Sign-out clears private music and playback state");

            auth.SetUser(new AuthenticatedUser("owner", "Owner"));
            var delayedLibrary = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            handler.LibraryDelay = delayedLibrary.Task;
            var refreshTask = viewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            await handler.LibraryRequested.Task.WaitAsync(TestContext.Current.CancellationToken);
            await viewModel.Session.SignOutAsync(cancellationToken: TestContext.Current.CancellationToken);
            delayedLibrary.SetResult();
            await refreshTask;

            Check(viewModel.Library.MyTracks.Count == 0 && viewModel.Library.Playlists.Count == 0,
                "Private responses arriving after sign-out cannot repopulate the library");

            handler.PlaylistDetailDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            auth.SetUser(new AuthenticatedUser("owner", "Owner"));
            var playlistRefreshTask = viewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            await handler.PlaylistDetailRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await viewModel.Session.SignOutAsync(cancellationToken: TestContext.Current.CancellationToken);
            handler.PlaylistDetailDelay.SetResult();
            await playlistRefreshTask;

            Check(viewModel.Library.MyTracks.Count == 0 && viewModel.Library.Playlists.Count == 0
                  && viewModel.Library.Albums.Count == 0,
                "A delayed playlist detail response cannot repopulate private data after sign-out");

            await RunAccountChangeCheckAsync();
        }

        async Task RunAccountChangeCheckAsync()
        {
            var accountAuth = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            var delayedHistory = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var accountHandler = new WorkflowRoutingHandler { ListeningHistoryDelay = delayedHistory.Task };
            using var accountHttp = new HttpClient(accountHandler);
            var accountApi = new MusifyApiClient(
                accountHttp,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                accountAuth,
                NullLoggerFactory.Instance);
            var queuedDispatcher = new QueuedDispatcher();
            await using var accountHost = new MusifyTestComposition(
                accountApi,
                new TestPlayBack(),
                accountAuth,
                dispatcher: queuedDispatcher,
                remoteQueue: new InMemoryRemoteQueue(),
                navigation: new NavigationService());
            var accountViewModel = accountHost.ViewModel;

            var accountLoad = accountViewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            await accountHandler.ListeningHistoryRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
            accountAuth.SetUser(new AuthenticatedUser("next-owner", "Next Owner"));
            delayedHistory.SetResult();
            await accountLoad;

            Check(accountViewModel.Home.RecentTracks.Count == 0 && queuedDispatcher.PendingCount > 0,
                "Account change invalidates a successful Home response before its UI-dispatched handler runs");
        }

        static string StatusLabel(TrackAudioStatus status)
        {
            var track = new Track(
                Guid.NewGuid(),
                "Status test",
                null,
                status,
                0,
                0,
                DateTime.UnixEpoch,
                DateTime.UnixEpoch,
                "owner",
                [],
                false);

            return new TrackViewModel(
                track,
                new InertViewModelActions(),
                new TrackRowOptions(IsLiked: false, Cover: null, QueueEntryId: null)).AudioStatusText;
        }
    }
}
