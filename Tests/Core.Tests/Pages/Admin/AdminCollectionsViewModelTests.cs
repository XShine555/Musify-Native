using System.ComponentModel;
using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Admin.Albums;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Admin.Playlists;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Admin
{
    // Saving and deleting administration playlists and albums, as the WebApp admin dialogs do.
    public sealed class AdminCollectionsViewModelTests : IAsyncDisposable
    {
        const string PlaylistPath = "/api/admin/playlists/00000000-0000-0000-0000-000000000011";

        const string AlbumPath = "/api/admin/albums/00000000-0000-0000-0000-000000000021";

        const string PlaylistJson = """
            {"id":"00000000-0000-0000-0000-000000000011","name":"Noches Indie","description":"Late songs",
             "ownerUserId":"102","ownerName":"Marina","visibility":"Public","trackCount":2,"lifeCycleStatus":"Active",
             "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-20T00:00:00Z","coAuthors":[{"userId":"103","name":"Leo"}]}
            """;

        const string ChangedPlaylistJson = """
            {"id":"00000000-0000-0000-0000-000000000011","name":"Noches","description":null,
             "ownerUserId":"102","ownerName":"Marina","visibility":"Private","trackCount":1,"lifeCycleStatus":"Active",
             "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-21T00:00:00Z","coAuthors":[]}
            """;

        const string AlbumJson = """
            {"id":"00000000-0000-0000-0000-000000000021","title":"City Lights","description":null,"releaseYear":2026,
             "ownerUserId":"102","ownerName":"Marina","trackCount":2,"lifeCycleStatus":"Active",
             "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-20T00:00:00Z"}
            """;

        const string ChangedAlbumJson = """
            {"id":"00000000-0000-0000-0000-000000000021","title":"City Lights","description":"Remastered","releaseYear":2026,
             "ownerUserId":"102","ownerName":"Marina","trackCount":2,"lifeCycleStatus":"Active",
             "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-21T00:00:00Z"}
            """;

        const string CollectionTracksJson = """
            {"tracks":[
              {"id":"00000000-0000-0000-0000-000000000001","title":"Midnight Echo","ownerUserId":"102","ownerName":"Marina","duration":245},
              {"id":"00000000-0000-0000-0000-000000000002","title":"Golden Hour","ownerUserId":"102","ownerName":"Marina","duration":233}
            ]}
            """;

        const string EmptyPage = """
            {"items":[],"pageNumber":1,"pageSize":25,"pageCount":1,"totalItemCount":0,"hasNextPage":false,"hasPreviousPage":false}
            """;

        readonly LibraryServer _server;

        bool _failsCollectionTracks;

        readonly HttpClient _http;

        readonly BackgroundWork _background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);

        readonly FakeTimeProvider _time = new FakeTimeProvider();

        public AdminCollectionsViewModelTests()
        {
            _server = new LibraryServer
            {
                Intercept = request =>
                {
                    var path = request.RequestUri?.AbsolutePath;
                    if (request.Method == HttpMethod.Put)
                    {
                        return path == PlaylistPath
                            ? TestResponses.JsonText(ChangedPlaylistJson, HttpStatusCode.OK)
                            : path == AlbumPath ? TestResponses.JsonText(ChangedAlbumJson, HttpStatusCode.OK) : null;
                    }

                    if (request.Method == HttpMethod.Post && path != null
                        && (path.EndsWith("/deletion", StringComparison.Ordinal) || path.EndsWith("/removal", StringComparison.Ordinal)))
                        return new HttpResponseMessage(HttpStatusCode.NoContent);

                    return path switch
                    {
                        "/api/admin/playlists" => TestResponses.JsonText(Page(PlaylistJson), HttpStatusCode.OK),
                        "/api/admin/albums" => TestResponses.JsonText(Page(AlbumJson), HttpStatusCode.OK),
                        PlaylistPath + "/tracks" or AlbumPath + "/tracks" => _failsCollectionTracks
                            ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                            : TestResponses.JsonText(CollectionTracksJson, HttpStatusCode.OK),
                        "/api/admin/tracks" or "/api/admin/users" => TestResponses.JsonText(EmptyPage, HttpStatusCode.OK),
                        _ => null
                    };
                }
            };
            _http = new HttpClient(_server);
        }

        public async ValueTask DisposeAsync()
        {
            await _background.DisposeAsync();
            _http.Dispose();
        }

        [Fact]
        public async Task SavingAPlaylistSendsEveryFieldWithTheEditedSongs()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var playlists = new AdminPlaylistsViewModel(Api(), session, _background, _time, new RecordingErrorReporter(), new InertActions(), Editors(session));
            playlists.Activate();
            await WhenAsync(playlists, () => !playlists.IsLoading && playlists.Items.Count == 1);
            playlists.EditCommand.Execute(playlists.Items[0]);
            var editor = playlists.Editor ?? throw new InvalidOperationException("The editor did not open.");
            await WhenAsync(editor, () => editor.CanSave || editor.Songs.HasSongs);

            editor.Name = " Noches ";
            editor.Description = "  ";
            editor.IsPublic = false;
            editor.Songs.RemoveCommand.Execute(editor.Songs.Songs[1]);
            editor.Reason = " Removed a duplicated song ";
            await playlists.SaveCommand.ExecuteAsync(null);

            var change = _server.Requests.Single(request => request.Method == HttpMethod.Put);
            Assert.Equal(PlaylistPath, change.Path);
            Assert.Equal(
                """{"ownerUserId":"102","name":"Noches","description":null,"visibility":"Private","trackIds":["00000000-0000-0000-0000-000000000001"],"reason":"Removed a duplicated song"}""",
                change.Body);
            Assert.Equal("Noches", playlists.Items[0].Name);
            Assert.Equal("Private", playlists.Items[0].VisibilityText);
            Assert.Null(playlists.Editor);
        }

        [Fact]
        public async Task RemovedPlaylistCoAuthorsAreTakenOffBeforeThePlaylistIsSaved()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var playlists = new AdminPlaylistsViewModel(Api(), session, _background, _time, new RecordingErrorReporter(), new InertActions(), Editors(session));
            playlists.Activate();
            await WhenAsync(playlists, () => !playlists.IsLoading && playlists.Items.Count == 1);
            playlists.EditCommand.Execute(playlists.Items[0]);
            var editor = playlists.Editor ?? throw new InvalidOperationException("The editor did not open.");
            await WhenAsync(editor.Songs, () => editor.Songs.HasSongs);

            Assert.True(editor.HasCoAuthors);
            editor.RemoveCoAuthorCommand.Execute("103");
            editor.Reason = "Left the project";
            await playlists.SaveCommand.ExecuteAsync(null);

            var writes = _server.Requests.Where(request => request.Method != HttpMethod.Get).ToArray();
            Assert.Equal(
                [$"POST {PlaylistPath}/co-authors/103/removal", $"PUT {PlaylistPath}"],
                writes.Select(request => $"{request.Method} {request.Path}"));
            Assert.Equal("""{"reason":"Left the project"}""", writes[0].Body);
            Assert.Empty(editor.CoAuthorTags);
        }

        [Fact]
        public async Task APlaylistCannotBeSavedWhenItsSongsFailToLoad()
        {
            // Saving sends the whole song list, so a list that never loaded would empty the playlist.
            _failsCollectionTracks = true;
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var playlists = new AdminPlaylistsViewModel(Api(), session, _background, _time, new RecordingErrorReporter(), new InertActions(), Editors(session));
            playlists.Activate();
            await WhenAsync(playlists, () => !playlists.IsLoading && playlists.Items.Count == 1);
            playlists.EditCommand.Execute(playlists.Items[0]);
            var editor = playlists.Editor ?? throw new InvalidOperationException("The editor did not open.");
            await WhenAsync(editor.Songs, () => editor.Songs.HasLoadError);
            editor.Reason = "Rename";
            await playlists.SaveCommand.ExecuteAsync(null);

            Assert.False(editor.CanSave);
            Assert.DoesNotContain(_server.Requests, request => request.Method == HttpMethod.Put);
        }

        [Fact]
        public async Task DeletingAPlaylistRecordsTheReasonAndRemovesItsRow()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var playlists = new AdminPlaylistsViewModel(Api(), session, _background, _time, new RecordingErrorReporter(), new InertActions(), Editors(session));
            playlists.Activate();
            await WhenAsync(playlists, () => !playlists.IsLoading && playlists.Items.Count == 1);

            playlists.RequestDeleteCommand.Execute(playlists.Items[0]);
            var deletion = playlists.Deletion ?? throw new InvalidOperationException("The confirmation did not open.");
            deletion.Reason = " Spam ";
            await playlists.ConfirmDeleteCommand.ExecuteAsync(null);

            var request = _server.Requests.Single(request => request.Path == PlaylistPath + "/deletion");
            Assert.Equal("""{"reason":"Spam"}""", request.Body);
            Assert.Empty(playlists.Items);
            Assert.Null(playlists.Deletion);
        }

        [Fact]
        public async Task SavingAnAlbumKeepsItsReleaseYearAndSongs()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var albums = new AdminAlbumsViewModel(Api(), session, _background, _time, new RecordingErrorReporter(), new InertActions(), Editors(session));
            albums.Activate();
            await WhenAsync(albums, () => !albums.IsLoading && albums.Items.Count == 1);
            albums.EditCommand.Execute(albums.Items[0]);
            var editor = albums.Editor ?? throw new InvalidOperationException("The editor did not open.");
            await WhenAsync(editor.Songs, () => editor.Songs.HasSongs);

            editor.Description = "Remastered";
            editor.Reason = "Added the description";
            await albums.SaveCommand.ExecuteAsync(null);

            var change = _server.Requests.Single(request => request.Method == HttpMethod.Put);
            Assert.Equal(AlbumPath, change.Path);
            Assert.Equal(
                """{"ownerUserId":"102","title":"City Lights","description":"Remastered","releaseYear":2026,"trackIds":["00000000-0000-0000-0000-000000000001","00000000-0000-0000-0000-000000000002"],"reason":"Added the description"}""",
                change.Body);
            Assert.Null(albums.Editor);
        }

        [Fact]
        public async Task DeletingAnAlbumRecordsTheReasonAndRemovesItsRow()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var albums = new AdminAlbumsViewModel(Api(), session, _background, _time, new RecordingErrorReporter(), new InertActions(), Editors(session));
            albums.Activate();
            await WhenAsync(albums, () => !albums.IsLoading && albums.Items.Count == 1);

            albums.RequestDeleteCommand.Execute(albums.Items[0]);
            var deletion = albums.Deletion ?? throw new InvalidOperationException("The confirmation did not open.");
            deletion.Reason = "Uploaded twice";
            await albums.ConfirmDeleteCommand.ExecuteAsync(null);

            var request = _server.Requests.Single(request => request.Path == AlbumPath + "/deletion");
            Assert.Equal("""{"reason":"Uploaded twice"}""", request.Body);
            Assert.Empty(albums.Items);
        }

        MusifyApiClient Api() =>
            new MusifyApiClient(
                _http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TestAuthentication(Administrator()),
                NullLoggerFactory.Instance);

        AdminEditorFactory Editors(SessionState session) => new AdminEditorFactory(Api(), session, _background, _time);

        static string Page(string item) =>
            $$"""{"items":[{{item}}],"pageNumber":1,"pageSize":25,"pageCount":1,"totalItemCount":1,"hasNextPage":false,"hasPreviousPage":false}""";

        static AuthenticatedUser Administrator() => new AuthenticatedUser("100", "Admin") { IsAdministrator = true };

        // Completes once the condition holds; property changes are the gate, the timeout only fails a broken test.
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

        sealed class InertActions : IAdminCatalogActions
        {
            public Task PlaySongAsync(AdminTrack track, CancellationToken cancellationToken) => Task.CompletedTask;

            public Task OpenPlaylistAsync(Guid playlistId, CancellationToken cancellationToken) => Task.CompletedTask;

            public Task OpenAlbumAsync(Guid albumId, CancellationToken cancellationToken) => Task.CompletedTask;
        }
    }
}
