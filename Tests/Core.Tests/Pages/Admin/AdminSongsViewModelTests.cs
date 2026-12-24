using System.ComponentModel;
using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Admin.Songs;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Admin
{
    public sealed class AdminSongsViewModelTests : IAsyncDisposable
    {
        const string TracksJson = """
            {"items":[
              {"id":"00000000-0000-0000-0000-000000000001","title":"Luz de la Ciudad","ownerUserId":"102","ownerName":"Marina",
               "tags":["Latin"],"duration":212,"audioStatus":"Completed","lifeCycleStatus":"Active",
               "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-20T00:00:00Z","coAuthors":[{"userId":"103","name":"Leo"}]},
              {"id":"00000000-0000-0000-0000-000000000002","title":"Paper Planes","ownerUserId":"103","ownerName":"Leo",
               "tags":["Indie"],"duration":198,"audioStatus":"Processing","lifeCycleStatus":"Active",
               "createdAt":"2026-10-19T00:00:00Z","updatedAt":"2026-10-19T00:00:00Z","coAuthors":[]}
            ],"pageNumber":1,"pageSize":25,"pageCount":1,"totalItemCount":2,"hasNextPage":false,"hasPreviousPage":false}
            """;

        const string UsersJson = """
            {"items":[{"id":"103","name":"Leo","firstName":null,"secondName":null,"profilePictureUrl":null,"role":"Listener",
              "createdAt":"2026-10-19T00:00:00Z","updatedAt":"2026-10-19T00:00:00Z"}],
             "pageNumber":1,"pageSize":25,"pageCount":1,"totalItemCount":1,"hasNextPage":false,"hasPreviousPage":false}
            """;

        const string MarinaJson = """
            {"items":[{"id":"102","name":"Marina","firstName":null,"secondName":null,"profilePictureUrl":null,"role":"Listener",
              "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-20T00:00:00Z"}],
             "pageNumber":1,"pageSize":25,"pageCount":1,"totalItemCount":1,"hasNextPage":false,"hasPreviousPage":false}
            """;

        const string ChangedTrackJson = """
            {"id":"00000000-0000-0000-0000-000000000001","title":"Luces de la Ciudad","ownerUserId":"102","ownerName":"Marina",
             "tags":["Latin"],"duration":212,"audioStatus":"Completed","lifeCycleStatus":"Active",
             "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-21T00:00:00Z","coAuthors":[{"userId":"103","name":"Leo"}]}
            """;

        const string AnaJson = """
            {"items":[{"id":"104","name":"Ana","firstName":null,"secondName":null,"profilePictureUrl":null,"role":"Listener",
              "createdAt":"2026-10-20T00:00:00Z","updatedAt":"2026-10-20T00:00:00Z"}],
             "pageNumber":1,"pageSize":25,"pageCount":1,"totalItemCount":1,"hasNextPage":false,"hasPreviousPage":false}
            """;

        const string PendingMemberJson = """
            {"userId":"103","name":"Leo","status":"Pending","invitedByUserId":"102","invitedAt":"2026-10-21T00:00:00Z","acceptedAt":null}
            """;

        const string FirstCoAuthorsPath = "/api/tracks/00000000-0000-0000-0000-000000000001/co-authors";

        const string FirstTrackPath = "/api/admin/tracks/00000000-0000-0000-0000-000000000001";

        readonly List<Uri> _trackRequests = [];

        readonly Queue<HttpStatusCode> _deletionStatuses = new Queue<HttpStatusCode>();

        readonly LibraryServer _server;

        readonly HttpClient _http;

        readonly BackgroundWork _background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);

        readonly FakeTimeProvider _time = new FakeTimeProvider();

        readonly RecordingActions _actions = new RecordingActions();

        public AdminSongsViewModelTests()
        {
            _server = new LibraryServer
            {
                Intercept = request =>
                {
                    var uri = request.RequestUri;
                    if (request.Method == HttpMethod.Put && uri?.AbsolutePath == FirstTrackPath)
                        return TestResponses.JsonText(ChangedTrackJson, HttpStatusCode.OK);

                    if (request.Method == HttpMethod.Post
                        && uri?.AbsolutePath == $"{FirstTrackPath}/co-authors/103/removal")
                        return new HttpResponseMessage(HttpStatusCode.NoContent);

                    if (request.Method == HttpMethod.Post && uri?.AbsolutePath == $"{FirstTrackPath}/deletion")
                    {
                        lock (_deletionStatuses)
                            return new HttpResponseMessage(_deletionStatuses.Dequeue());
                    }

                    if (uri != null && uri.AbsolutePath == "/api/admin/tracks")
                    {
                        lock (_trackRequests)
                            _trackRequests.Add(uri);
                        return TestResponses.JsonText(TracksJson, HttpStatusCode.OK);
                    }

                    if (uri?.AbsolutePath == FirstCoAuthorsPath)
                    {
                        return request.Method == HttpMethod.Post
                            ? TestResponses.JsonText(PendingMemberJson, HttpStatusCode.OK)
                            : TestResponses.JsonText("""{"items":[]}""", HttpStatusCode.OK);
                    }

                    if (uri?.AbsolutePath != "/api/admin/users")
                        return null;

                    if (uri.Query.Contains("search=ana", StringComparison.Ordinal))
                        return TestResponses.JsonText(AnaJson, HttpStatusCode.OK);

                    var users = uri.Query.Contains("search=mar", StringComparison.Ordinal) ? MarinaJson : UsersJson;
                    return TestResponses.JsonText(users, HttpStatusCode.OK);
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
        public async Task AnAdministratorSeesTheSongsOfEveryAccount()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);

            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);

            Assert.Equal(["Luz de la Ciudad", "Paper Planes"], songs.Items.Select(row => row.Title));
            Assert.True(songs.Items[0].IsPublished);
            Assert.False(songs.Items[1].IsPublished);
            Assert.Equal(["Marina", "Leo"], songs.Items[0].Contributors);
            Assert.Contains("pageSize=25", TrackRequests().Single().Query, StringComparison.Ordinal);
        }

        [Fact]
        public async Task TheFirstPageOfTheListIsPendingUntilItArrives()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            var response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _server.PathGates["/api/admin/tracks"] = response.Task;

            songs.Activate();
            try
            {
                await WhenAsync(songs, () => songs.IsPending);

                Assert.False(songs.IsEmpty);
                Assert.False(songs.IsLoadingMore);
            }
            finally
            {
                response.SetResult();
            }

            await WhenAsync(songs, () => !songs.IsPending && songs.Items.Count == 2);
        }

        [Fact]
        public async Task AListenerNeverRequestsAdministrationSongs()
        {
            using var session = new SessionState(new TestAuthentication(new AuthenticatedUser("101", "Listener")), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);

            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading);

            Assert.Empty(songs.Items);
            Assert.DoesNotContain(_server.Requests, request => request.Path.StartsWith("/api/admin/", StringComparison.Ordinal));
        }

        [Fact]
        public async Task SearchWaitsForTypingToSettle()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);

            songs.SearchText = "luz";
            Assert.Single(TrackRequests());
            _time.Advance(TimeSpan.FromMilliseconds(300));
            await WhenAsync(songs, () => !songs.IsLoading && TrackRequests().Count == 2);

            Assert.Contains("search=luz", TrackRequests()[1].Query, StringComparison.Ordinal);
        }

        [Fact]
        public async Task ChoosingSeveralOwnersFiltersTheSongsByEachAccount()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs.Owner, () => songs.Owner.Options.Any(option => option.Value == "103"));

            songs.Owner.ChooseCommand.Execute(songs.Owner.Options.Single(option => option.Value == "103"));
            await WhenAsync(songs, () => !songs.IsLoading && TrackRequests().Count == 2);
            songs.Owner.SearchText = "mar";
            _time.Advance(TimeSpan.FromMilliseconds(300));
            await WhenAsync(songs.Owner, () => songs.Owner.Options.Any(option => option.Value == "102"));
            songs.Owner.ChooseCommand.Execute(songs.Owner.Options.Single(option => option.Value == "102"));
            await WhenAsync(songs, () => !songs.IsLoading && TrackRequests().Count == 3);

            Assert.Equal(["103", "102"], OwnerIds(TrackRequests()[2]));
            Assert.Equal("Leo, Marina", songs.Owner.DisplayText);
            Assert.All(
                songs.Owner.Options.Where(option => option.Value == "102" || option.Value == "103"),
                option => Assert.True(option.IsSelected));
        }

        [Fact]
        public async Task ChoosingAChosenOwnerAgainRemovesItFromTheFilter()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs.Owner, () => songs.Owner.Options.Any(option => option.Value == "103"));

            songs.Owner.ChooseCommand.Execute(songs.Owner.Options.Single(option => option.Value == "103"));
            await WhenAsync(songs, () => !songs.IsLoading && TrackRequests().Count == 2);
            songs.Owner.ChooseCommand.Execute(songs.Owner.Options.Single(option => option.Value == "103"));
            await WhenAsync(songs, () => !songs.IsLoading && TrackRequests().Count == 3);

            Assert.Empty(OwnerIds(TrackRequests()[2]));
            Assert.Equal("All owners", songs.Owner.DisplayText);
            Assert.DoesNotContain(songs.Owner.Options, option => option.Value == null && option.IsEnabled);
        }

        [Fact]
        public async Task GenreAndStatusFiltersReachTheApi()
        {
            _server.AvailableGenres.Add(new AvailableGenre("Latin", []));
            _server.AvailableGenres.Add(new AvailableGenre("Indie", []));
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs.Genre, () => songs.Genre.Options.Any(option => option.Value == "Indie"));
            await WhenAsync(songs, () => !songs.IsLoading && TrackRequests().Count == 1);

            songs.Genre.ChooseCommand.Execute(songs.Genre.Options.Single(option => option.Value == "Indie"));
            await WhenAsync(songs, () => !songs.IsLoading && TrackRequests().Count == 2);
            songs.ChooseStatusCommand.Execute(songs.StatusOptions.Single(option => option.Label == "Draft"));
            await WhenAsync(songs, () => !songs.IsLoading && TrackRequests().Count == 3);

            Assert.Contains("genre=Indie", TrackRequests()[2].Query, StringComparison.Ordinal);
            Assert.Contains("status=Draft", TrackRequests()[2].Query, StringComparison.Ordinal);
            Assert.Equal("Indie", songs.Genre.DisplayText);
            Assert.Equal("Draft", songs.StatusDisplayText);
        }

        [Fact]
        public async Task OnlyPublishedSongsPlay()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);

            await songs.PlayCommand.ExecuteAsync(songs.Items[1]);
            await songs.PlayCommand.ExecuteAsync(songs.Items[0]);

            Assert.Equal(["Luz de la Ciudad"], _actions.Played.Select(track => track.Title));
        }

        [Fact]
        public async Task EditingASongStartsFromItsCurrentValues()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);

            songs.EditCommand.Execute(songs.Items[0]);

            Assert.Equal("Luz de la Ciudad", songs.Editor?.Title);
            Assert.Equal("Marina", songs.Editor?.Author.DisplayText);
            songs.CloseEditorCommand.Execute(null);
            Assert.Null(songs.Editor);
        }

        [Fact]
        public async Task SavingASongSendsItsTitleGenresAndReasonAndShowsTheChangedRow()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.EditCommand.Execute(songs.Items[0]);
            var editor = songs.Editor ?? throw new InvalidOperationException("The editor did not open.");

            editor.Title = " Luces de la Ciudad ";
            editor.Reason = " Typo in the title ";
            await songs.SaveCommand.ExecuteAsync(null);

            var change = _server.Requests.Single(request => request.Method == HttpMethod.Put);
            Assert.Equal(FirstTrackPath, change.Path);
            Assert.Equal("""{"ownerUserId":"102","title":"Luces de la Ciudad","tags":["Latin"],"reason":"Typo in the title"}""", change.Body);
            Assert.Equal("Luces de la Ciudad", songs.Items[0].Title);
            Assert.Null(songs.Editor);
        }

        [Fact]
        public async Task RemovedCoAuthorsAreTakenOffWithTheReasonBeforeTheSongIsSaved()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.EditCommand.Execute(songs.Items[0]);
            var editor = songs.Editor ?? throw new InvalidOperationException("The editor did not open.");

            Assert.Equal(["Leo"], editor.Contributors.Tags.Select(tag => tag.Label));
            editor.Contributors.RemoveCommand.Execute("103");
            editor.Genres = ["Latin", "Pop"];
            editor.Reason = "Requested by the owner";
            await songs.SaveCommand.ExecuteAsync(null);

            var writes = _server.Requests.Where(request => request.Method != HttpMethod.Get).ToArray();
            Assert.Equal(
                [$"POST {FirstTrackPath}/co-authors/103/removal", $"PUT {FirstTrackPath}"],
                writes.Select(request => $"{request.Method} {request.Path}"));
            Assert.Equal("""{"reason":"Requested by the owner"}""", writes[0].Body);
            Assert.Equal("""{"ownerUserId":"102","title":"Luz de la Ciudad","tags":["Latin","Pop"],"reason":"Requested by the owner"}""", writes[1].Body);
            Assert.Empty(editor.Contributors.Tags);
        }

        [Fact]
        public async Task ARemovedCoAuthorCanBeRestoredAndOthersCannotBeInvitedByANonOwner()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.EditCommand.Execute(songs.Items[0]);
            var contributors = songs.Editor?.Contributors ?? throw new InvalidOperationException("The editor did not open.");

            var status = Assert.Single(contributors.Options);
            Assert.False(contributors.CanInvite);
            Assert.Equal("Only the song owner can invite contributors.", status.Label);

            contributors.RemoveCommand.Execute("103");
            var restore = Assert.Single(contributors.Options);
            Assert.Equal("Restore Leo", restore.Label);

            contributors.ChooseCommand.Execute(restore);
            Assert.Equal(["Leo"], contributors.Tags.Select(tag => tag.Label));
            Assert.Empty(contributors.RemovedCoAuthorIds);
        }

        [Fact]
        public async Task TheSongOwnerInvitesANewCoAuthorWhenSaving()
        {
            var owner = new AuthenticatedUser("102", "Marina") { IsAdministrator = true };
            using var session = new SessionState(new TestAuthentication(owner), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.EditCommand.Execute(songs.Items[0]);
            var editor = songs.Editor ?? throw new InvalidOperationException("The editor did not open.");
            var contributors = editor.Contributors;

            contributors.SearchText = "ana";
            _time.Advance(TimeSpan.FromMilliseconds(300));
            await WhenAsync(contributors, () => contributors.Options.Any(option => option.Label == "Ana"));
            contributors.ChooseCommand.Execute(contributors.Options.Single(option => option.Label == "Ana"));
            Assert.Equal(["Leo", "Ana"], contributors.Tags.Select(tag => tag.Label));

            editor.Reason = "New contributor";
            await songs.SaveCommand.ExecuteAsync(null);

            var invitation = _server.Requests.Single(request => request.Method == HttpMethod.Post && request.Path == FirstCoAuthorsPath);
            Assert.Equal("""{"userId":"104"}""", invitation.Body);
            Assert.Null(songs.Editor);
        }

        [Fact]
        public async Task ASongNeedsAtLeastOneGenre()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.EditCommand.Execute(songs.Items[0]);
            var editor = songs.Editor ?? throw new InvalidOperationException("The editor did not open.");

            editor.Reason = "Cleanup";
            editor.Genres = [];

            Assert.False(editor.CanSave);
        }

        [Fact]
        public async Task ASongCannotBeSavedWithoutAReason()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.EditCommand.Execute(songs.Items[0]);
            var editor = songs.Editor ?? throw new InvalidOperationException("The editor did not open.");

            editor.Reason = "   ";
            await songs.SaveCommand.ExecuteAsync(null);

            Assert.False(editor.CanSave);
            Assert.DoesNotContain(_server.Requests, request => request.Method == HttpMethod.Put);
        }

        [Fact]
        public async Task DeletingASongRecordsTheReasonAndRemovesItsRow()
        {
            _deletionStatuses.Enqueue(HttpStatusCode.NoContent);
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);

            songs.RequestDeleteCommand.Execute(songs.Items[0]);
            var deletion = songs.Deletion ?? throw new InvalidOperationException("The confirmation did not open.");
            deletion.Reason = " Duplicate upload ";
            await songs.ConfirmDeleteCommand.ExecuteAsync(null);

            var request = _server.Requests.Single(request => request.Path == $"{FirstTrackPath}/deletion");
            Assert.Equal("Delete Luz de la Ciudad?", deletion.Title);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("""{"reason":"Duplicate upload"}""", request.Body);
            Assert.Equal(["Paper Planes"], songs.Items.Select(row => row.Title));
            Assert.Null(songs.Deletion);
        }

        [Fact]
        public async Task DismissingClosesTheFailureThenTheConfirmation()
        {
            _deletionStatuses.Enqueue(HttpStatusCode.InternalServerError);
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.RequestDeleteCommand.Execute(songs.Items[0]);
            var deletion = songs.Deletion ?? throw new InvalidOperationException("The confirmation did not open.");
            deletion.Reason = "Duplicate upload";
            await songs.ConfirmDeleteCommand.ExecuteAsync(null);

            Assert.True(songs.TryDismiss());
            Assert.False(songs.Action.HasFailed);
            Assert.Same(deletion, songs.Deletion);
            Assert.True(songs.TryDismiss());
            Assert.Null(songs.Deletion);
            Assert.False(songs.TryDismiss());
        }

        [Fact]
        public async Task DismissingClosesTheOpenEditor()
        {
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.EditCommand.Execute(songs.Items[0]);

            Assert.True(songs.TryDismiss());

            Assert.Null(songs.Editor);
        }

        [Fact]
        public async Task AFailedDeletionKeepsTheRowUntilTryAgainSucceeds()
        {
            _deletionStatuses.Enqueue(HttpStatusCode.InternalServerError);
            _deletionStatuses.Enqueue(HttpStatusCode.NoContent);
            using var session = new SessionState(new TestAuthentication(Administrator()), NullLogger<SessionState>.Instance);
            var songs = CreateSongs(session);
            songs.Activate();
            await WhenAsync(songs, () => !songs.IsLoading && songs.Items.Count == 2);
            songs.RequestDeleteCommand.Execute(songs.Items[0]);
            var deletion = songs.Deletion ?? throw new InvalidOperationException("The confirmation did not open.");
            deletion.Reason = "Duplicate upload";

            await songs.ConfirmDeleteCommand.ExecuteAsync(null);
            Assert.True(songs.Action.HasFailed);
            Assert.Equal(2, songs.Items.Count);
            Assert.Same(deletion, songs.Deletion);

            await songs.Action.RetryCommand.ExecuteAsync(null);
            Assert.False(songs.Action.HasFailed);
            Assert.Equal(["Paper Planes"], songs.Items.Select(row => row.Title));
            Assert.Null(songs.Deletion);
        }

        AdminSongsViewModel CreateSongs(SessionState session)
        {
            var api = new MusifyApiClient(
                _http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TestAuthentication(Administrator()),
                NullLoggerFactory.Instance);
            var errors = new RecordingErrorReporter();
            var editors = new AdminEditorFactory(api, session, _background, _time, errors);

            return new AdminSongsViewModel(api, session, _background, _time, errors, _actions, editors);
        }

        static string[] OwnerIds(Uri request) =>
            request.Query.TrimStart('?')
                .Split('&')
                .Where(part => part.StartsWith("ownerUserId=", StringComparison.Ordinal))
                .Select(part => part["ownerUserId=".Length..])
                .ToArray();

        List<Uri> TrackRequests()
        {
            lock (_trackRequests)
                return [.. _trackRequests];
        }

        static AuthenticatedUser Administrator() => new AuthenticatedUser("100", "Admin") { IsAdministrator = true };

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

        sealed class RecordingActions : IAdminCatalogActions
        {
            public List<AdminTrack> Played { get; } = [];

            public Task PlaySongAsync(AdminTrack track, CancellationToken cancellationToken)
            {
                Played.Add(track);
                return Task.CompletedTask;
            }

            public Task OpenPlaylistAsync(Guid playlistId, CancellationToken cancellationToken) => Task.CompletedTask;

            public Task OpenAlbumAsync(Guid albumId, CancellationToken cancellationToken) => Task.CompletedTask;
        }
    }
}
