using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.VisualTests.Support
{
    sealed partial class VisualFixture
    {
        sealed partial class FixtureApiHandler
        {
            static readonly DateTime _adminDate = new DateTime(2026, 10, 21, 14, 32, 0, DateTimeKind.Utc);

            // Declared first: the other fixtures read their owner ids from it.
            static readonly AdminUser[] _adminUsers =
            [
                new AdminUser("312345678901234567", "ZITADEL Admin", null, null, null, UserRole.Administrator, _adminDate, _adminDate),
                new AdminUser("312345678901234568", "Marina Solís", null, null, null, UserRole.Listener, _adminDate, _adminDate),
                new AdminUser("312345678901234569", "Leo Park", null, null, null, UserRole.Listener, _adminDate, _adminDate),
                new AdminUser("312345678901234570", "Ava Chen", null, null, null, UserRole.Listener, _adminDate, _adminDate)
            ];

            static readonly AdminTrack[] _adminTracks =
            [
                AdminTrackOf(1, "Midnight Echo", "ZITADEL Admin", ["Electronic", "Ambient"], 245, TrackAudioStatus.Completed),
                AdminTrackOf(2, "Luz de la Ciudad", "Marina Solís", ["Latin", "Pop"], 212, TrackAudioStatus.Completed),
                AdminTrackOf(3, "Paper Planes", "Leo Park", ["Indie"], 198, TrackAudioStatus.Processing),
                AdminTrackOf(4, "Northern Lights", "Ava Chen", ["Ambient"], 301, TrackAudioStatus.Completed),
                AdminTrackOf(5, "Static Hearts", "Marina Solís", ["Rock", "Punk"], 176, TrackAudioStatus.Failed),
                AdminTrackOf(6, "Golden Hour", "Leo Park", ["Soul", "RnB"], 233, TrackAudioStatus.Completed)
            ];

            static readonly AdminPlaylist[] _adminPlaylists =
            [
                AdminPlaylistOf(11, "Noches Indie", "Marina Solís", 14, PlaylistVisibility.Public),
                AdminPlaylistOf(12, "Focus Flow", "Leo Park", 22, PlaylistVisibility.Private),
                AdminPlaylistOf(13, "Sunday Calm", "Ava Chen", 11, PlaylistVisibility.Public),
                AdminPlaylistOf(14, "Road Trip", "ZITADEL Admin", 1, PlaylistVisibility.Public)
            ];

            static readonly AdminAlbum[] _adminAlbums =
            [
                AdminAlbumOf(21, "City Lights", "Marina Solís", 8),
                AdminAlbumOf(22, "Paper Skies", "Leo Park", 1),
                AdminAlbumOf(23, "Quiet Waters", "Ava Chen", 12)
            ];

            static readonly AdminActivity[] _adminActivity =
            [
                AdminActivityOf(31, AdminResourceKind.Track, "Midnight Echo", AdminChange.Updated, "Fixed the title spelling.", 0),
                AdminActivityOf(32, AdminResourceKind.Track, "Luz de la Ciudad", AdminChange.CoAuthorRemoved, "Requested by the owner.", 203),
                AdminActivityOf(33, AdminResourceKind.PlayList, "Noches Indie", AdminChange.Updated, "Removed a duplicated song.", 1307),
                AdminActivityOf(34, AdminResourceKind.Album, "City Lights", AdminChange.OwnerTransferred, "Moved to the label account.", 2880)
            ];

            Task<HttpResponseMessage>? CreateAdminResponseAsync(HttpRequestMessage request, string path)
            {
                if (request.Method != HttpMethod.Get || !path.StartsWith("/api/admin/", StringComparison.Ordinal))
                    return null;

                var search = ReadQuery(request, "search");
                return path switch
                {
                    "/api/admin/overview" => JsonAsync(new AdminOverview(1284, 316, 94, _adminActivity.Take(3).ToArray())),
                    "/api/admin/storage" => JsonAsync(new StorageUsage(
                        100_000_000_000, 46_100_000_000, 38_400_000_000, 6_200_000_000, 1_500_000_000, _adminDate)),
                    "/api/admin/tracks" => JsonAsync(AdminPage(_adminTracks
                        .Where(track => Matches(search, track.Title, track.OwnerName))
                        .Where(track => MatchesOwners(ReadQueryValues(request, "ownerUserId"), track))
                        .Where(track => ReadQuery(request, "genre") == null || track.Tags.Contains(ReadQuery(request, "genre")))
                        .Where(track => MatchesStatus(ReadQuery(request, "status"), track))
                        .ToArray())),
                    "/api/admin/playlists" => JsonAsync(AdminPage(_adminPlaylists
                        .Where(playlist => Matches(search, playlist.Name, playlist.OwnerName)).ToArray())),
                    "/api/admin/albums" => JsonAsync(AdminPage(_adminAlbums
                        .Where(album => Matches(search, album.Title, album.OwnerName)).ToArray())),
                    "/api/admin/users" => JsonAsync(AdminPage(_adminUsers
                        .Where(user => Matches(search, user.Name, user.Id)).ToArray())),
                    "/api/admin/activity" => JsonAsync(AdminPage(_adminActivity
                        .Where(entry => Matches(search, entry.ResourceName, entry.ActorName, entry.Reason)).ToArray())),
                    _ when path.EndsWith("/tracks", StringComparison.Ordinal) => JsonAsync(new AdminCollectionTracks(
                        _adminTracks.Take(3)
                            .Select(track => new AdminCollectionTrack(track.Id, track.Title, track.OwnerUserId, track.OwnerName, track.Duration))
                            .ToArray())),
                    _ => null
                };
            }

            static bool MatchesOwners(IReadOnlyList<string> ownerUserIds, AdminTrack track) =>
                ownerUserIds.Count == 0 || ownerUserIds.Contains(track.OwnerUserId);

            // The API publishes a track once its audio is processed and it is not being removed.
            static bool MatchesStatus(string? status, AdminTrack track)
            {
                if (status == null)
                    return true;

                var isPublished = track.AudioStatus == TrackAudioStatus.Completed
                    && track.LifeCycleStatus == LifeCycleStatus.Active;
                return isPublished == (status == "Published");
            }

            static string[] ReadQueryValues(HttpRequestMessage request, string key)
            {
                var query = request.RequestUri?.Query.TrimStart('?') ?? string.Empty;
                return query.Split('&', StringSplitOptions.RemoveEmptyEntries)
                    .Select(part => part.Split('=', 2))
                    .Where(pair => pair.Length == 2 && Uri.UnescapeDataString(pair[0]) == key)
                    .Select(pair => Uri.UnescapeDataString(pair[1]))
                    .ToArray();
            }

            static string? ReadQuery(HttpRequestMessage request, string key)
            {
                var query = request.RequestUri?.Query.TrimStart('?') ?? string.Empty;
                foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
                {
                    var pair = part.Split('=', 2);
                    if (pair.Length == 2 && Uri.UnescapeDataString(pair[0]) == key)
                        return Uri.UnescapeDataString(pair[1]);
                }

                return null;
            }

            static bool Matches(string? search, params string[] values) =>
                search == null || values.Any(value => value.Contains(search, StringComparison.OrdinalIgnoreCase));

            static Page<T> AdminPage<T>(IReadOnlyList<T> items) =>
                new Page<T>(items, 1, 25, 1, items.Count, HasPreviousPage: false, HasNextPage: false);

            static Guid AdminId(int number) => Guid.Parse($"00000000-0000-0000-0000-{number:000000000000}");

            static string OwnerId(string owner) => _adminUsers.First(user => user.Name == owner).Id;

            static AdminTrack AdminTrackOf(
                int number,
                string title,
                string owner,
                IReadOnlyList<string> tags,
                double durationSeconds,
                TrackAudioStatus status) =>
                new AdminTrack(
                    AdminId(number),
                    title,
                    OwnerId(owner),
                    owner,
                    tags,
                    durationSeconds,
                    status,
                    LifeCycleStatus.Active,
                    _adminDate.AddDays(-number),
                    _adminDate,
                    number == 2 ? [new CoAuthor(OwnerId("Leo Park"), "Leo Park")] : []);

            static AdminPlaylist AdminPlaylistOf(int number, string name, string owner, int trackCount, PlaylistVisibility visibility) =>
                new AdminPlaylist(
                    AdminId(number),
                    name,
                    "Songs for late evenings.",
                    OwnerId(owner),
                    owner,
                    visibility,
                    trackCount,
                    LifeCycleStatus.Active,
                    _adminDate,
                    _adminDate,
                    []);

            static AdminAlbum AdminAlbumOf(int number, string title, string owner, int trackCount) =>
                new AdminAlbum(AdminId(number), title, null, 2026, OwnerId(owner), owner, trackCount, LifeCycleStatus.Active, _adminDate, _adminDate);

            static AdminActivity AdminActivityOf(
                int number,
                AdminResourceKind kind,
                string resource,
                AdminChange change,
                string reason,
                int minutesAgo) =>
                new AdminActivity(
                    AdminId(number),
                    OwnerId("ZITADEL Admin"),
                    "ZITADEL Admin",
                    kind,
                    AdminId(number + 100),
                    resource,
                    change,
                    reason,
                    _adminDate.AddMinutes(-minutesAgo));
        }
    }
}
