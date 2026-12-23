using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class RemotePlayBackFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            var auth = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            var backend = new RemotePlayBackBackend();
            using var http = new HttpClient(backend);
            var options = new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") };
            var api = new MusifyApiClient(http, TestApi.StorageClient, options, auth, NullLoggerFactory.Instance);
            var remote = new RemoteQueueClient(
                http,
                options,
                auth,
                TestDevice.Create(),
                new NoPlayBackPresence(),
                NullLogger<RemoteQueueClient>.Instance);
            var audio = new RemotePlayBackAudio();
            await using var host = new MusifyTestComposition(api, audio, auth, remote, new ImmediateUiDispatcher(), new NavigationService());
            var viewModel = host.ViewModel;

            await viewModel.Session.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(!viewModel.Shell.HasError, "Remote playback initializes with the catalog");
            Check(
                viewModel.Player.CurrentTrack?.Id == RemotePlayBackBackend.TrackId && audio.PlayCalls == 0,
                "Restoring a shared queue displays its track without starting audio");
            Check(
                viewModel.Player.TakeOverPlayBackCommand.CanExecute(null)
                    && viewModel.Player.PlayPauseCommand.CanExecute(null),
                "A different active device can be controlled and taken over");

            await viewModel.Player.SeekAsync(90, cancellationToken: TestContext.Current.CancellationToken);

            Check(
                backend.SeekRequests == 1 && audio.SeekCalls == 0,
                "Seeking another device's playback sends the command without moving local audio");

            await viewModel.Player.TakeOverPlayBackCommand.ExecuteAsync(null);

            Check(
                remote.OwnsPlayBack && !viewModel.Player.IsPlaying,
                "Taking over a paused session preserves its paused state");
            Check(audio.PlayCalls == 0, "Taking over a paused session never briefly starts native audio");

            await viewModel.Player.SeekAsync(34, cancellationToken: TestContext.Current.CancellationToken);

            Check(
                backend.SeekEntryMismatches == 0 && backend.SeekRequests >= 1,
                "Seeking is bound to the current queue entry");
            Check(
                backend.SeekRequests == 2
                    && remote.Snapshot?.State.PositionSeconds == 34
                    && viewModel.Player.PositionSeconds == 34,
                "Owned seeking updates the authoritative queue and the visible position");

            await viewModel.Player.PlayPauseCommand.ExecuteAsync(null);

            Check(
                viewModel.Player.IsPlaying && audio.PlayCalls > 0,
                "A paused restored session starts real audio when Play is requested");

            await auth.SignOutAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(
                viewModel.Player.CurrentTrack == null && viewModel.Queue.Items.Count == 0 && audio.StopCalls > 0,
                "Signing out cancels remote playback and clears the visible queue");
        }
    }
}
