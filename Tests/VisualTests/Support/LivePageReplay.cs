using System.Net;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native;
using Musify.Native.App;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Session;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shell.Services;

namespace Musify.Native.VisualTests.Support
{
    static class LivePageReplay
    {
        public static void Run(string snapshotPath, string directory)
        {
            using var snapshot = JsonDocument.Parse(File.ReadAllText(snapshotPath));
            var user = snapshot.RootElement.GetProperty("user");
            var authentication = new SnapshotAuthentication(
                new AuthenticatedUser(user.GetProperty("id").GetString()!, user.GetProperty("name").GetString()!));
            var responses = snapshot.RootElement.GetProperty("responses").EnumerateObject().ToDictionary(
                item => Canonical(item.Name),
                item => new LiveResponse(
                    item.Value.GetProperty("status").GetInt32(),
                    item.Value.GetProperty("body").GetString()!));

            foreach (var width in new[] { 1025, 1360 })
            {
                var http = new HttpClient(new SnapshotHandler(responses));
                var playback = new FixturePlayback();
                var api = new MusifyApiClient(
                    http,
                    new MusifyApiOptions { BaseAddress = new Uri("http://localhost:5111/") },
                    authentication, NullLogger<MusifyApiClient>.Instance);
                var navigation = new NavigationService();
                var dispatcher = new AvaloniaUiDispatcher();
                var composition = AppComposition.CreateForTesting(
                    api,
                    playback,
                    authentication,
                    new LocalOnlyQueue(),
                    http,
                    navigation,
                    dispatcher);
                var model = composition.ViewModel;
                var view = new MainView(composition);
                var window = new MainWindow(view) { Width = width, Height = 844 };
                window.Show();
                Wait(window, model);
                Check(model);
                Console.WriteLine($"Live payload replay: {model.Library.MyTracks.Count} managed tracks, {model.Library.FavoriteTracks.Count} favorites, {model.Library.Playlists.Count} playlists, {model.Library.Albums.Count} albums.");

                foreach (var destination in new[] { "Home", "Explore", "Music", "Library", "Favorites", "Albums" })
                {
                    VisualHarness.Navigate(view, width, destination);
                    Wait(window, model);
                    Check(model);
                    VisualHarness.Capture(window, directory, $"live-{destination.ToLowerInvariant()}-{width}");
                }

                model.Profile
                    .LoadUserProfileAsync(authentication.CurrentUser.Id, cancellationToken: CancellationToken.None)
                    .CompleteSynchronously();
                Wait(window, model);
                Check(model);
                VisualHarness.Capture(window, directory, $"live-profile-{width}");

                if (model.Library.Playlists.Count > 0)
                {
                    model.Library.Playlists[0].OpenCommand.ExecuteAsync(null).CompleteSynchronously();
                    Wait(window, model);
                    Check(model);
                    VisualHarness.Capture(window, directory, $"live-collection-{width}");
                }

                VisualHarness.Navigate(view, width, "Music");
                if (model.Library.MyTracks.Count > 0)
                {
                    model.Library.Editor.EditTrackCommand.Execute(model.Library.MyTracks[0]);
                    Wait(window, model);
                    Check(model);
                    VisualHarness.Capture(window, directory, $"live-track-editor-{width}");
                    model.Library.Editor.CancelEditorCommand.Execute(null);
                }

                model.Library.Editor.CreateAlbumCommand.Execute(null);
                Wait(window, model);
                Check(model);
                VisualHarness.Capture(window, directory, $"live-album-editor-{width}");
                model.Library.Editor.CancelEditorCommand.Execute(null);

                VisualHarness.Navigate(view, width, "Music");
                model.Library.Editor.UploadCommand.Execute(null);
                Wait(window, model);
                Check(model);
                VisualHarness.Capture(window, directory, $"live-upload-{width}");

                window.Close();
                view.DisposeAsync().CompleteSynchronously();
                Dispatcher.UIThread.RunJobs();
            }
        }

        static string Canonical(string path)
        {
            var parts = path.Split('?', 2);
            return parts[0] + (parts.Length == 2
                ? "?" + string.Join('&', parts[1].Split('&').Order(StringComparer.Ordinal))
                : string.Empty);
        }

        static void Wait(Window window, MusifyViewModel model)
        {
            var started = Environment.TickCount64;
            do
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                if (!model.IsBusy)
                    return;
                Thread.Sleep(10);
            } while (Environment.TickCount64 - started < 5000);

            throw new TimeoutException("Live payload replay did not become idle.");
        }

        static void Check(MusifyViewModel model)
        {
            if (model.HasError)
                throw new InvalidOperationException("Live payload replay: " + model.ErrorMessage);
        }

        sealed record LiveResponse(int Status, string Body);

        sealed class SnapshotHandler(IReadOnlyDictionary<string, LiveResponse> responses) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                if (request.Method != HttpMethod.Get)
                    throw new InvalidOperationException("Live snapshot replay does not permit mutations.");
                if (!responses.TryGetValue(Canonical(request.RequestUri!.PathAndQuery), out var response))
                    throw new InvalidOperationException("Missing live snapshot route: " + request.RequestUri.PathAndQuery);

                return Task.FromResult(new HttpResponseMessage((HttpStatusCode)response.Status)
                {
                    Content = new StringContent(response.Body, Encoding.UTF8, "application/json")
                });
            }
        }

        sealed class SnapshotAuthentication(AuthenticatedUser currentUser) : IAuthenticationSession
        {
            public AuthenticatedUser CurrentUser => currentUser;

            public bool IsConfigured => true;

            public event EventHandler? CurrentUserChanged
            {
                add
                {
                }

                remove
                {
                }
            }

            public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
                ValueTask.FromResult<string?>("offline-snapshot");

            public Task SignInAsync(CancellationToken cancellationToken) => Task.CompletedTask;

            public Task SignOutAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        }
    }
}
