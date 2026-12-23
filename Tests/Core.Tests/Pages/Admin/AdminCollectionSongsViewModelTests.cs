using System.ComponentModel;
using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Admin
{
    public sealed class AdminCollectionSongsViewModelTests : IAsyncDisposable
    {
        static readonly Guid _playlistId = Guid.Parse("00000000-0000-0000-0000-000000000011");

        const string PlaylistTracksJson = """
            {"tracks":[{"id":"00000000-0000-0000-0000-000000000001","title":"Midnight Echo","ownerUserId":"100",
              "ownerName":"Admin","duration":245}]}
            """;

        const string CandidatesJson = """
            {"items":[
              {"id":"00000000-0000-0000-0000-000000000001","title":"Midnight Echo","ownerUserId":"100","ownerName":"Admin",
               "tags":[],"duration":245,"audioStatus":"Completed","lifeCycleStatus":"Active",
               "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-20T00:00:00Z","coAuthors":[]},
              {"id":"00000000-0000-0000-0000-000000000002","title":"Golden Hour","ownerUserId":"103","ownerName":"Leo",
               "tags":[],"duration":233,"audioStatus":"Completed","lifeCycleStatus":"Active",
               "createdAt":"2026-10-19T00:00:00Z","updatedAt":"2026-10-19T00:00:00Z","coAuthors":[]}
            ],"pageNumber":1,"pageSize":25,"pageCount":1,"totalItemCount":2,"hasNextPage":false,"hasPreviousPage":false}
            """;

        readonly HttpClient _http;

        readonly BackgroundWork _background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);

        public AdminCollectionSongsViewModelTests()
        {
            var server = new LibraryServer
            {
                Intercept = request => request.RequestUri?.AbsolutePath switch
                {
                    "/api/admin/playlists/00000000-0000-0000-0000-000000000011/tracks" =>
                        TestResponses.JsonText(PlaylistTracksJson, HttpStatusCode.OK),
                    "/api/admin/tracks" => TestResponses.JsonText(CandidatesJson, HttpStatusCode.OK),
                    _ => null
                }
            };
            _http = new HttpClient(server);
        }

        public async ValueTask DisposeAsync()
        {
            await _background.DisposeAsync();
            _http.Dispose();
        }

        [Fact]
        public async Task TheEditorListsTheCollectionAndOffersOnlySongsItDoesNotHave()
        {
            var administrator = new AuthenticatedUser("100", "Admin") { IsAdministrator = true };
            using var session = new SessionState(new TestAuthentication(administrator), NullLogger<SessionState>.Instance);
            var api = new MusifyApiClient(
                _http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TestAuthentication(administrator),
                NullLoggerFactory.Instance);
            var songs = new AdminCollectionSongsViewModel(
                api,
                session,
                _background,
                new FakeTimeProvider(),
                new RecordingErrorReporter(),
                AdminCollectionKind.Playlist,
                _playlistId);

            songs.Open();
            await WhenAsync(songs, () => songs.HasSongs && songs.AddOptions.Count == 2);

            Assert.Equal("Songs, 1", songs.LabelText);
            Assert.Equal("Remove Midnight Echo from the playlist", songs.Songs[0].RemoveLabel);
            Assert.False(songs.AddOptions[0].IsEnabled);
            Assert.Equal("Golden Hour, Leo", songs.AddOptions[1].Label);

            songs.SelectedAddOption = songs.AddOptions[1];
            Assert.Equal(["Midnight Echo", "Golden Hour"], songs.Songs.Select(song => song.Title));
            Assert.Equal("No songs to add", Assert.Single(songs.AddOptions).Label);

            songs.RemoveCommand.Execute(songs.Songs[0]);
            Assert.Equal("Songs, 1", songs.LabelText);
            Assert.Equal("Midnight Echo, Admin", songs.AddOptions[1].Label);

            Assert.Equal("Search songs in this playlist", songs.SongSearchLabel);
            songs.SongFilter = " golden ";
            Assert.Equal(["Golden Hour"], songs.VisibleSongs.Select(song => song.Title));
            songs.SongFilter = "nothing";
            Assert.True(songs.HasNoFilterMatches);
            songs.SelectedAddOption = songs.AddOptions[1];
            Assert.Equal(["Golden Hour", "Midnight Echo"], songs.VisibleSongs.Select(song => song.Title));
        }

        static async Task WhenAsync(INotifyPropertyChanged source, Func<bool> condition)
        {
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            PropertyChangedEventHandler handler = (_, _) =>
            {
                if (condition())
                    done.TrySetResult();
            };
            source.PropertyChanged += handler;
            try
            {
                if (condition())
                    done.TrySetResult();

                await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
            finally
            {
                source.PropertyChanged -= handler;
            }
        }
    }
}
