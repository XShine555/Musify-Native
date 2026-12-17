using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.Support.TestApi;
using static Musify.Native.Core.Tests.Support.TestData;
using Musify.Native.Core.Api.Http;

namespace Musify.Native.Core.Tests.Library
{
    public sealed class LibraryStoreFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            await CheckSignedOutFallbackAsync();
            await CheckSectionsAndLikesAsync();
            await CheckLikeDuringFullRefreshAsync();
            await CheckDelayedResponseAfterAccountChangeAsync();
        }

        async Task CheckSignedOutFallbackAsync()
        {
            var authentication = new TestAuthentication(null);
            using var session = new SessionState(authentication, NullLogger<SessionState>.Instance);
            using var store = new LibraryStore(UnreachableMusifyApi.Create(), session, NullLogger<LibraryStore>.Instance);
            using var lease = session.Capture(
                AuthRequirement.Optional,
                cancellationToken: TestContext.Current.CancellationToken);
            var error = await store.RefreshAsync(lease);

            Check(error == null && store.Snapshot.IsLoaded && store.Snapshot.AccountId == null &&
                  store.Snapshot.OwnedTracks.Count == 0 && store.Snapshot.FavoriteTracks.Count == 0,
                "A signed-out library publishes an empty snapshot without calling the API");

            var tracks = new TrackLibraryService(UnreachableMusifyApi.Create(), session, store);
            var rejected = false;
            try
            {
                await tracks.DeleteAsync(lease, Guid.Empty);
            }
            catch (SignInRequiredException)
            {
                rejected = true;
            }

            Check(rejected, "A signed-out track write is rejected before any request");
        }

        async Task CheckSectionsAndLikesAsync()
        {
            var authentication = CreateAuthentication(accountId: "owner");
            var failAlbums = false;
            var failPlaylistEndpoint = false;
            Guid? failPlaylistDetails = null;
            var likeResult = false;
            var owned = Track(1, owner: "owner", title: null);
            var coOwned = Track(2, "another-owner", title: null);
            var firstFavorite = Track(3, owner: "owner", title: null);
            var secondFavorite = Track(4, owner: "owner", title: null);
            var playlist = Playlist(1, "Owner playlist");
            var secondPlaylist = Playlist(2, "Second playlist");
            IReadOnlyList<Playlist> playlists = [playlist];
            var album = Album(1, owner: "owner");
            var handler = new DelegatingTestHandler((request, _) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/api/likes/toggle")
                    return Task.FromResult(TestResponses.Json(likeResult, statusCode: HttpStatusCode.OK));
                if (path == "/api/likes")
                    return Task.FromResult(
                        TestResponses.Page<Track>(
                            [firstFavorite, secondFavorite],
                            totalCount: null,
                            pageNumber: 1,
                            hasNextPage: false));
                if (path == "/api/tracks/users/owner")
                    return Task.FromResult(
                        TestResponses.Page<Track>([owned, coOwned], totalCount: null, pageNumber: 1, hasNextPage: false));
                if (path == "/api/playlists/users/owner")
                    return Task.FromResult(failPlaylistEndpoint
                        ? TestResponses.Empty(HttpStatusCode.ServiceUnavailable)
                        : TestResponses.Page(playlists, totalCount: null, pageNumber: 1, hasNextPage: false));
                if (path == "/api/albums/users/owner")
                    return Task.FromResult(failAlbums
                        ? TestResponses.Empty(HttpStatusCode.ServiceUnavailable)
                        : TestResponses.Page<Album>([album], totalCount: null, pageNumber: 1, hasNextPage: false));
                if (path.EndsWith("/tracks", StringComparison.Ordinal) && failPlaylistDetails != null &&
                    path.Contains(failPlaylistDetails.Value.ToString("D"), StringComparison.Ordinal))
                    return Task.FromResult(TestResponses.Empty(HttpStatusCode.ServiceUnavailable));
                if (path.EndsWith("/tracks", StringComparison.Ordinal))
                    return Task.FromResult(TestResponses.Page<Track>([], totalCount: 7, pageNumber: 1, hasNextPage: false));
                return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
            });

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication, NullLogger<SessionState>.Instance);
            using var store = new LibraryStore(CreateApi(http, authentication), session, NullLogger<LibraryStore>.Instance);
            using var lease = session.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);

            var error = await store.RefreshAsync(lease);
            var snapshot = store.Snapshot;

            Check(error == null, "Complete library refresh has no section error");
            Check(snapshot.OwnedTracks.Select(track => track.Id).SequenceEqual([owned.Id]),
                "Owned tracks exclude coauthored tracks with another owner");
            Check(snapshot.FavoriteTracks.Select(track => track.Id).SequenceEqual([firstFavorite.Id, secondFavorite.Id]),
                "Favorite refresh preserves the API order");
            Check(snapshot.Playlists.Single().TrackCount == 7, "Playlist summaries keep the API total count");
            Check(snapshot.Albums.Single().Id == album.Id, "Album records remain raw domain models");
            Check(((IList<Track>)snapshot.OwnedTracks).IsReadOnly, "Snapshot lists are immutable defensive copies");

            failAlbums = true;
            var partialError = await store.RefreshAsync(lease);

            Check(partialError is AggregateException && store.Snapshot.Albums.Single().Id == album.Id,
                "A failed album endpoint reports partial failure and preserves the same-account album section");

            failPlaylistEndpoint = true;
            var playlistEndpointError = await store.RefreshAsync(lease);

            Check(playlistEndpointError is AggregateException
                  && store.Snapshot.Playlists.Single().Playlist.Id == playlist.Id,
                "A failed playlist endpoint preserves the same-account playlist section");

            failPlaylistEndpoint = false;
            playlists = [playlist, secondPlaylist];
            failPlaylistDetails = playlist.Id;
            var detailError = await store.RefreshAsync(lease);

            Check(detailError is AggregateException && store.Snapshot.Playlists.Select(item => item.Playlist.Id)
                      .SequenceEqual([secondPlaylist.Id]),
                "A playlist whose detail request fails is omitted while other refreshed summaries remain");

            failPlaylistDetails = null;

            likeResult = false;
            var liked = await store.ToggleLikeAsync(lease, firstFavorite);

            Check(!liked && store.Snapshot.FavoriteTracks.All(track => track.Id != firstFavorite.Id),
                "ToggleLike uses the server's false result and removes the favorite");

            likeResult = true;
            var addedTrack = Track(5, owner: "owner", title: null);

            Check(await store.ToggleLikeAsync(lease, addedTrack), "ToggleLike returns the server's true result");
            Check(store.Snapshot.FavoriteTracks.Select(track => track.Id).SequenceEqual([secondFavorite.Id, addedTrack.Id]),
                "A newly liked track appends after the remaining favorite order");

            var sameAccountSnapshot = store.Snapshot;
            authentication.SetUser(new AuthenticatedUser("owner", "Renamed owner"));
            var retagged = store.Snapshot;

            Check(retagged.FavoriteTracks
                    .Select(track => track.Id)
                    .SequenceEqual(sameAccountSnapshot.FavoriteTracks.Select(track => track.Id))
                  && retagged.SessionGeneration > sameAccountSnapshot.SessionGeneration
                  && !store.IsCurrentSnapshot(sameAccountSnapshot),
                "A same-account authentication event retains records and retags the snapshot generation");
        }

        async Task CheckLikeDuringFullRefreshAsync()
        {
            var authentication = CreateAuthentication(accountId: "owner");
            var holdFavorites = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var favoritesRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var owned = Track(10, owner: "owner", title: null);
            var firstFavorite = Track(11, owner: "owner", title: null);
            var secondFavorite = Track(12, owner: "owner", title: null);
            var album = Album(10, owner: "owner");
            var playlist = Playlist(10, name: "Playlist");
            var newlyLiked = Track(13, owner: "owner", title: null);
            var handler = new DelegatingTestHandler(async (request, _) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/api/likes/toggle")
                    return TestResponses.Json(true, statusCode: HttpStatusCode.OK);
                if (path == "/api/likes")
                {
                    favoritesRequested.TrySetResult();
                    await holdFavorites.Task.WaitAsync(TestContext.Current.CancellationToken);
                    return TestResponses.Page<Track>(
                        [firstFavorite, secondFavorite],
                        totalCount: null,
                        pageNumber: 1,
                        hasNextPage: false);
                }

                if (path == "/api/tracks/users/owner")
                    return TestResponses.Page<Track>([owned], totalCount: null, pageNumber: 1, hasNextPage: false);
                if (path == "/api/playlists/users/owner")
                    return TestResponses.Page<Playlist>([playlist], totalCount: null, pageNumber: 1, hasNextPage: false);
                if (path == "/api/albums/users/owner")
                    return TestResponses.Page<Album>([album], totalCount: null, pageNumber: 1, hasNextPage: false);
                if (path.EndsWith("/tracks", StringComparison.Ordinal))
                    return TestResponses.Page<Track>([], totalCount: 2, pageNumber: 1, hasNextPage: false);
                return TestResponses.Empty(HttpStatusCode.NotFound);
            });

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication, NullLogger<SessionState>.Instance);
            using var store = new LibraryStore(CreateApi(http, authentication), session, NullLogger<LibraryStore>.Instance);
            using var lease = session.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);
            var refresh = store.RefreshAsync(lease);
            await favoritesRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));

            Check(await store.ToggleLikeAsync(lease, newlyLiked),
                "Concurrent like request returns its authoritative result");

            holdFavorites.SetResult();
            await refresh;

            var snapshot = store.Snapshot;

            Check(snapshot.FavoriteTracks
                    .Select(track => track.Id)
                    .SequenceEqual([firstFavorite.Id, secondFavorite.Id, newlyLiked.Id]),
                "An older favorites response merges a successful like while retaining its other rows");
            Check(snapshot.OwnedTracks.Single().Id == owned.Id && snapshot.Albums.Single().Id == album.Id,
                "A concurrent like does not discard unrelated full-refresh sections");
        }

        async Task CheckDelayedResponseAfterAccountChangeAsync()
        {
            var authentication = CreateAuthentication(accountId: "owner");
            var releaseTracks = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tracksRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var staleTrack = Track(20, owner: "owner", title: null);
            var handler = new DelegatingTestHandler(async (request, _) =>
            {
                if (request.RequestUri!.AbsolutePath == "/api/tracks/users/owner")
                {
                    tracksRequested.TrySetResult();
                    await releaseTracks.Task.WaitAsync(TestContext.Current.CancellationToken);
                    return TestResponses.Page<Track>([staleTrack], totalCount: null, pageNumber: 1, hasNextPage: false);
                }

                if (request.RequestUri.AbsolutePath == "/api/likes")
                    return TestResponses.Page<Track>([], totalCount: null, pageNumber: 1, hasNextPage: false);
                if (request.RequestUri.AbsolutePath == "/api/playlists/users/owner")
                    return TestResponses.Page<Playlist>([], totalCount: null, pageNumber: 1, hasNextPage: false);
                if (request.RequestUri.AbsolutePath == "/api/albums/users/owner")
                    return TestResponses.Page<Album>([], totalCount: null, pageNumber: 1, hasNextPage: false);
                return TestResponses.Empty(statusCode: HttpStatusCode.NoContent);
            });

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication, NullLogger<SessionState>.Instance);
            using var store = new LibraryStore(CreateApi(http, authentication), session, NullLogger<LibraryStore>.Instance);
            using var lease = session.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);
            var refresh = store.RefreshAsync(lease);
            await tracksRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
            authentication.SetUser(new AuthenticatedUser("next-owner", "Next owner"));
            releaseTracks.SetResult();

            try
            {
                await refresh;
            }
            catch (OperationCanceledException)
            {
            }

            Check(store.Snapshot.AccountId == "next-owner" && store.Snapshot.OwnedTracks.Count == 0,
                "A delayed old-account response cannot repopulate the new account snapshot");
            Check(store.IsCurrentSnapshot(store.Snapshot), "The replacement account snapshot remains current");
        }
    }
}
