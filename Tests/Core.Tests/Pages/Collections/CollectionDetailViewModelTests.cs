using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Pages.Collections
{
    public sealed class CollectionDetailViewModelTests
    {
        const string OriginalDescription = "Old text";

        [Fact]
        public async Task LibraryUsesThePlaylistCountReturnedByTheServer()
        {
            var server = new LibraryServer();
            var playlist = TestData.Playlist(1, "Mix") with { TrackCount = 7 };
            server.OwnedPlaylists.Add(playlist);
            await using var host = new ViewModelHost(
                server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);

            await host.InitializeAsync();

            Assert.Equal(7, Assert.Single(host.ViewModel.Library.Playlists).TrackCount);
            Assert.DoesNotContain(server.Requests, request => request.Path == $"/api/playlists/{playlist.Id:D}/tracks");
        }

        [Fact]
        public async Task APlaylistCoauthorCanEditAndLeaveButCannotDeleteThePlaylist()
        {
            var server = new LibraryServer();
            var playlist = TestData.Playlist(1, "Shared") with { Role = ResourceRole.CoAuthor, TrackCount = 0 };
            server.OwnedPlaylists.Add(playlist);
            await using var host = new ViewModelHost(
                server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            await host.InitializeAsync();
            var library = host.ViewModel.Library;
            var token = TestContext.Current.CancellationToken;
            await library.OpenAsync(Assert.Single(library.Playlists), token);

            Assert.True(library.CanManageSelectedCollection);
            Assert.True(library.CanLeaveSelectedPlaylist);
            Assert.False(library.CanDeleteSelectedPlaylist);
            await library.Edits.DeletePlaylistAsync(playlist.Id, token);

            Assert.DoesNotContain(server.Requests, request => request.Method == HttpMethod.Delete);
        }

        [Fact]
        public async Task ActivatedPageShowsTheSelectedPlaylistCountsAndDescription()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);
            var detail = host.Detail;

            Assert.True(detail.HasCollection);
            Assert.Equal("Mix", detail.Collection?.Title);
            Assert.Equal(2, detail.DisplayedTracks.Count);
            Assert.Equal("2 songs", detail.TrackCountText);
            Assert.Equal("4 min 00 s", detail.DurationText);
            Assert.Equal(OriginalDescription, detail.DescriptionText);
            Assert.True(detail.ShowDescription);
            Assert.True(detail.HasTracks);
            Assert.False(detail.ShowEmptyState);
        }

        [Fact]
        public async Task SearchMatchesTitleOrArtistAndRenumbersTheRows()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            host.Detail.SearchText = "  BETA ";
            host.Host.Time.Advance(SearchDebouncer.SearchDelay);
            Assert.Equal(new[] { "Beta" }, host.Detail.DisplayedTracks.Select(track => track.Title).ToArray());
            Assert.Equal(1, host.Detail.DisplayedTracks[0].RowNumber);

            host.Detail.SearchText = "   ";
            host.Host.Time.Advance(SearchDebouncer.SearchDelay);
            Assert.Equal(2, host.Detail.DisplayedTracks.Count);
        }

        [Fact]
        public async Task SearchWaitsForTypingToPauseAndRefreshesOnce()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);
            var changes = 0;
            host.Detail.DisplayedTracks.CollectionChanged += (_, _) => changes++;

            host.Detail.SearchText = "b";
            host.Host.Time.Advance(SearchDebouncer.SearchDelay - TimeSpan.FromMilliseconds(1));
            host.Detail.SearchText = "be";
            host.Host.Time.Advance(SearchDebouncer.SearchDelay - TimeSpan.FromMilliseconds(1));

            Assert.Equal(2, host.Detail.DisplayedTracks.Count);
            Assert.Equal(0, changes);

            host.Host.Time.Advance(TimeSpan.FromMilliseconds(1));

            Assert.Equal(new[] { "Beta" }, host.Detail.DisplayedTracks.Select(track => track.Title).ToArray());
            Assert.Equal(1, changes);
        }

        [Fact]
        public async Task SearchKeepsTheRowsThatStillMatchInPlace()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);
            var beta = host.Detail.DisplayedTracks[1];

            host.Detail.SearchText = "beta";
            host.Host.Time.Advance(SearchDebouncer.SearchDelay);

            Assert.Same(beta, Assert.Single(host.Detail.DisplayedTracks));
        }

        [Fact]
        public async Task EmptyPlaylistShowsTheEmptyStateAndTheDescriptionPlaceholder()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: false, description: null);

            Assert.True(host.Detail.ShowEmptyState);
            Assert.False(host.Detail.HasTracks);
            Assert.Equal("0 songs", host.Detail.TrackCountText);
            Assert.Equal("Add a description", host.Detail.DescriptionText);
            Assert.True(host.Detail.ShowDescription);
        }

        [Fact]
        public async Task UnknownMetadataFieldIsRejectedInsteadOfEditingTheDescription()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => host.Detail.BeginMetadataEdit(CollectionMetadataField.Unknown));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => host.Detail.SaveMetadataAsync(
                CollectionMetadataField.Unknown,
                "New text",
                cancellationToken: TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task OwnerEditsTheDescriptionAndTheSaveReachesTheServer()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            Assert.Equal(OriginalDescription, host.Detail.BeginMetadataEdit(CollectionMetadataField.Description));
            var outcome = await host.Detail.SaveMetadataAsync(
                CollectionMetadataField.Description,
                "New text",
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(MetadataSaveOutcome.Saved, outcome);
            Assert.Equal("New text", host.Detail.DescriptionText);
            Assert.Equal("New text", PlaylistUpdate(host.Host, "description"));
            Assert.Equal("Mix", PlaylistUpdate(host.Host, "name"));
            Assert.Equal("Private", PlaylistUpdate(host.Host, "visibility"));
        }

        [Fact]
        public async Task TitleEditSendsTheCurrentDescriptionAndVisibilityToo()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            Assert.Equal(
                MetadataSaveOutcome.Saved,
                await host.Detail.SaveMetadataAsync(
                    CollectionMetadataField.Title,
                    "Renamed",
                    cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal("Renamed", PlaylistUpdate(host.Host, "name"));
            Assert.Equal(OriginalDescription, PlaylistUpdate(host.Host, "description"));
            Assert.Equal("Private", PlaylistUpdate(host.Host, "visibility"));
        }

        [Fact]
        public async Task TitleEditRejectsBlankAndOverlongNamesWithoutARequest()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            var blank = await host.Detail.SaveMetadataAsync(
                CollectionMetadataField.Title,
                "   ",
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(MetadataSaveOutcome.ValidationFailed, blank);
            Assert.Equal("Enter a playlist name of up to 50 characters.", host.Detail.MetadataValidationMessage);
            Assert.True(host.Detail.HasMetadataValidation);

            var tooLong = await host.Detail.SaveMetadataAsync(
                CollectionMetadataField.Title,
                new string('x', 51),
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(MetadataSaveOutcome.ValidationFailed, tooLong);
            Assert.Empty(PutRequests(host.Host));
        }

        [Fact]
        public async Task DescriptionRejectsOverlongText()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            var overlong = await host.Detail.SaveMetadataAsync(
                CollectionMetadataField.Description,
                new string('d', 257),
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(MetadataSaveOutcome.ValidationFailed, overlong);
            Assert.Equal("Keep the description within 256 characters.", host.Detail.MetadataValidationMessage);

            Assert.Empty(PutRequests(host.Host));
        }

        [Fact]
        public async Task BlankDescriptionClearsAnExistingDescriptionOnTheServer()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            var cleared = await host.Detail.SaveMetadataAsync(
                CollectionMetadataField.Description,
                "   ",
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(MetadataSaveOutcome.Saved, cleared);
            var body = JsonElement.Parse(Assert.Single(PutRequests(host.Host)).Body!);
            Assert.Equal(JsonValueKind.Null, body.GetProperty("description").ValueKind);
            Assert.Equal("Mix", body.GetProperty("name").GetString());
            Assert.Null(host.Host.Server.OwnedPlaylists[0].Description);
            Assert.False(host.Detail.ShowDescription && host.Detail.DescriptionText == OriginalDescription);
        }

        [Fact]
        public async Task UnchangedValueClosesWithoutSendingARequest()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            Assert.Equal(
                MetadataSaveOutcome.Unchanged,
                await host.Detail.SaveMetadataAsync(
                    CollectionMetadataField.Title,
                    "Mix",
                    cancellationToken: TestContext.Current.CancellationToken));
            Assert.Equal(
                MetadataSaveOutcome.Unchanged,
                await host.Detail.SaveMetadataAsync(
                    CollectionMetadataField.Description,
                    OriginalDescription,
                    cancellationToken: TestContext.Current.CancellationToken));
            Assert.Empty(PutRequests(host.Host));
        }

        [Fact]
        public async Task ServerFailureReturnsFailedAndLeavesTheSavedTitleUnchanged()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);
            host.Host.Server.Intercept = request => request.Method == HttpMethod.Put
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : null;

            var outcome = await host.Detail.SaveMetadataAsync(
                CollectionMetadataField.Title,
                "Renamed",
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(MetadataSaveOutcome.Failed, outcome);
            Assert.True(host.Host.ViewModel.Library.HasError);
            Assert.Equal("Mix", host.Detail.BeginMetadataEdit(CollectionMetadataField.Title));
        }

        [Fact]
        public async Task ForeignPlaylistCannotBeEditedOrDeleted()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);
            var foreign = new CollectionViewModel(
                "Foreign",
                null,
                null,
                new InertViewModelActions(),
                playlist: LibrarySeed.Playlist(9, "Foreign", description: null),
                album: null,
                mix: null,
                cover: null,
                artistName: null);
            await host.Host.ViewModel.Library.OpenAsync(foreign, TestContext.Current.CancellationToken);

            Assert.False(host.Detail.CanEditMetadata);
            Assert.Null(host.Detail.BeginMetadataEdit(CollectionMetadataField.Title));
            Assert.Equal(
                MetadataSaveOutcome.NotEditable,
                await host.Detail.SaveMetadataAsync(
                    CollectionMetadataField.Title,
                    "Changed",
                    cancellationToken: TestContext.Current.CancellationToken));
            host.Detail.RequestDeletePlaylist();
            Assert.False(host.Detail.IsDeleteConfirmationOpen);
        }

        [Fact]
        public async Task DeletingAPlaylistNeedsConfirmationThenReturnsToTheLibrary()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            host.Detail.RequestDeletePlaylist();
            Assert.True(host.Detail.IsDeleteConfirmationOpen);
            Assert.Equal("Delete playlist ‘Mix’ permanently?", host.Detail.DeleteConfirmationMessage);

            await host.Detail.ConfirmDeletePlaylistAsync(TestContext.Current.CancellationToken);

            Assert.Single(
                host.Host.Server.Requests,
                request => request.Method == HttpMethod.Delete
                    && request.Path.StartsWith("/api/playlists/", StringComparison.Ordinal));
            Assert.Empty(host.Host.Server.OwnedPlaylists);
            Assert.Equal(NativeRoute.Library, host.Host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task ConfirmWithoutARequestedDeleteSendsNothing()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            await host.Detail.ConfirmDeletePlaylistAsync(TestContext.Current.CancellationToken);

            Assert.DoesNotContain(host.Host.Server.Requests, request => request.Method == HttpMethod.Delete);
            Assert.Single(host.Host.Server.OwnedPlaylists);
        }

        [Fact]
        public async Task DeactivatedPageStopsShowingTheSelectedCollection()
        {
            await using var host = await OpenOwnedPlaylistAsync(withTracks: true, description: OriginalDescription);

            host.Detail.Deactivate();
            Assert.False(host.Detail.HasCollection);
            Assert.Empty(host.Detail.DisplayedTracks);

            host.Detail.Activate();
            Assert.Equal("Mix", host.Detail.Collection?.Title);
        }

        static IReadOnlyList<ServerRequest> PutRequests(ViewModelHost host) =>
            host.Server.Requests.Where(request => request.Method == HttpMethod.Put).ToArray();

        static string? PlaylistUpdate(ViewModelHost host, string property)
        {
            var body = Assert.Single(PutRequests(host)).Body!;
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() : null;
        }

        static async Task<OpenDetail> OpenOwnedPlaylistAsync(bool withTracks, string? description)
        {
            var server = new LibraryServer();
            var playlist = LibrarySeed.Playlist(1, "Mix", description);
            server.OwnedPlaylists.Add(playlist);
            if (withTracks)
                server.PlaylistTracks[playlist.Id] =
                [
                    TestData.Track(1, title: "Alpha", owner: "owner"),
                    TestData.Track(2, title: "Beta", owner: "owner")
                ];
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            await host.InitializeAsync();
            await host.ViewModel.Library.OpenAsync(host.ViewModel.Library.Playlists[0], TestContext.Current.CancellationToken);
            var detail = new CollectionDetailViewModel(host.ViewModel.Library, host.ViewModel.Search.Tracks);
            detail.Activate();
            return new OpenDetail(host, detail);
        }

        sealed record OpenDetail(ViewModelHost Host, CollectionDetailViewModel Detail) : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => Host.DisposeAsync();
        }
    }
}
