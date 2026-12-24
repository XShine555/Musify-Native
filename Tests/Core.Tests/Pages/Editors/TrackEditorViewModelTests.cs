using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Editors
{
    public sealed class TrackEditorViewModelTests
    {
        [Fact]
        public async Task OpeningASongLoadsItsFormAndCoauthors()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;

            host.ViewModel.Library.Editor.OpenTrackEditor(host.ViewModel.Library.MyTracks[0]);
            Assert.False(editor.CanSave);
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal("Alpha", editor.Title);
            Assert.Equal(new[] { "Rock" }, editor.Tags.ToArray());
            Assert.True(editor.CanSave);
            Assert.Equal("Save changes", editor.SaveLabel);
            Assert.False(editor.IsExplicit);
            Assert.Equal(NativeRoute.TrackEditor, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task SaveNeedsANonBlankTitleAndAtLeastOneGenre()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;
            editor.Load(host.ViewModel.Library.MyTracks[0]);
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);

            editor.Title = "   ";
            Assert.False(editor.CanSave);
            editor.Title = "Alpha";
            editor.Tags = [];
            Assert.False(editor.CanSave);
            editor.Tags = ["Pop"];
            Assert.True(editor.CanSave);
        }

        [Fact]
        public async Task SaveSendsTheTrimmedTitleAndGenresThenReturnsToMusic()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);
            editor.Title = "  Renamed  ";
            editor.Tags = ["Pop", "Rock"];

            await editor.SaveCommand.ExecuteAsync(null);

            var putRequest = Assert.Single(host.Server.Requests, request => request.Method == HttpMethod.Put);
            var body = JsonElement.Parse(putRequest.Body!);
            Assert.Equal("Renamed", body.GetProperty("title").GetString());
            Assert.Equal(
                new[] { "Pop", "Rock" },
                body.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()).ToArray());
            Assert.Equal("Renamed", host.Server.OwnedTracks[0].Title);
            Assert.Equal(string.Empty, editor.ValidationMessage);
            Assert.Equal(NativeRoute.Music, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task SavingShowsTheReturnedSongWithoutReloadingTheLibrary()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);
            editor.Title = "Renamed";
            host.Server.Requests.Clear();

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal(HttpMethod.Put, Assert.Single(host.Server.Requests).Method);
            Assert.Equal(["Renamed", "Beta"], library.MyTracks.Select(track => track.Title));
        }

        [Fact]
        public async Task ServerFailureKeepsTheEditorOpenWithItsDraft()
        {
            await using var host = await CreateHostAsync();
            host.Server.Intercept = request => request.Method == HttpMethod.Put
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : null;
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);
            editor.Title = "Unsaved";

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.True(editor.HasValidationMessage);
            Assert.False(editor.IsSaving);
            Assert.Equal("Unsaved", editor.Title);
            Assert.Equal(NativeRoute.TrackEditor, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task ChosenCoverIsUploadedBeforeTheSongUpdate()
        {
            await using var storage = new TestUploadServer();
            await using var host = await CreateHostAsync();
            host.Server.StorageUploadUrl = storage.UploadUrl;
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);
            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal(1, storage.RequestCount);
            Assert.Single(
                host.Server.Requests,
                request => request.Method == HttpMethod.Post && request.Path == "/api/tracks/upload-picture");
            Assert.Single(
                host.Server.Requests,
                request => request.Method == HttpMethod.Put && request.Path == $"/api/tracks/{library.MyTracks[0].Id:D}");
            Assert.Equal(NativeRoute.Music, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task ZeroByteCoverIsRejectedWithoutAnUpdate()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);
            editor.SetCover(TestUploads.Cover(size: 0, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal("The selected cover image has no readable content.", editor.ValidationMessage);
            Assert.DoesNotContain(host.Server.Requests, request => request.Method == HttpMethod.Put);
        }

        [Fact]
        public async Task CoverPlaceholderHidesOnceACoverIsChosen()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;
            editor.Load(host.ViewModel.Library.MyTracks[0]);
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);

            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));

            Assert.False(editor.ShowCoverPlaceholder);
        }

        [Fact]
        public async Task ClearEmptiesTheForm()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;
            editor.Load(host.ViewModel.Library.MyTracks[1]);
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);

            editor.Clear();

            Assert.Null(editor.Track);
            Assert.Equal(string.Empty, editor.Title);
            Assert.Empty(editor.Tags);
            Assert.False(editor.CanSave);
        }

        [Fact]
        public async Task AFailedInvitationCanBeRetriedWithoutRemovingTheSameMemberAgain()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            var membersPath = $"/api/tracks/{library.MyTracks[0].Id:D}/co-authors";
            var pending = new CoAuthorMember("101", "Existing invite", CoAuthorStatus.Pending, "owner",
                DateTime.UnixEpoch, null);
            var invitee = new CoAuthorMember("102", "New invite", CoAuthorStatus.Pending, "owner",
                DateTime.UnixEpoch, null);
            host.Server.SearchUsers.Add(new UserSummary("102", invitee.Name, null, null, null, false));
            var shouldFailInvitation = true;
            host.Server.Intercept = request =>
            {
                if (request.Method == HttpMethod.Get && request.RequestUri?.AbsolutePath == membersPath)
                    return TestResponses.JsonText(
                        """{"items":[{"userId":"101","name":"Existing invite","status":"Pending","invitedByUserId":"owner","invitedAt":"1970-01-01T00:00:00Z"}]}""",
                        HttpStatusCode.OK);

                if (request.Method == HttpMethod.Delete && request.RequestUri?.AbsolutePath == membersPath + "/101")
                    return TestResponses.Empty(HttpStatusCode.NoContent);

                if (request.Method == HttpMethod.Post && request.RequestUri?.AbsolutePath == membersPath)
                {
                    return shouldFailInvitation
                        ? TestResponses.Empty(HttpStatusCode.ServiceUnavailable)
                        : TestResponses.JsonText(
                            """{"userId":"102","name":"New invite","status":"Pending","invitedByUserId":"owner","invitedAt":"1970-01-01T00:00:00Z"}""",
                            HttpStatusCode.Created);
                }

                return null;
            };
            await editor.CoAuthors.LoadAsync(TestContext.Current.CancellationToken);

            var member = Assert.Single(editor.CoAuthors.Members);
            Assert.Equal(pending.Status, member.Status);
            editor.CoAuthors.RemoveCommand.Execute(member);
            editor.CoAuthors.Query = invitee.Name;
            var search = editor.CoAuthors.SearchCommand.ExecuteAsync(null);
            host.Time.Advance(TimeSpan.FromMilliseconds(250));
            await search;
            editor.CoAuthors.AddCommand.Execute(Assert.Single(editor.CoAuthors.Results));
            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal(NativeRoute.TrackEditor, host.Navigation.CurrentRoute);
            Assert.True(editor.HasValidationMessage);

            shouldFailInvitation = false;
            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal(NativeRoute.Music, host.Navigation.CurrentRoute);
            Assert.Single(host.Server.Requests, request => request.Method == HttpMethod.Delete);
            Assert.Equal(2, host.Server.Requests.Count(request =>
                request.Method == HttpMethod.Post && request.Path == membersPath && request.Body == """{"userId":"102"}"""));
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var server = new LibraryServer();
            server.OwnedTracks.AddRange([
                LibrarySeed.Track(1, "Alpha", TrackAudioStatus.Completed, "Rock"),
                LibrarySeed.Track(2, "Beta", TrackAudioStatus.Completed, "Jazz")
            ]);
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            await host.InitializeAsync();
            return host;
        }
    }
}
