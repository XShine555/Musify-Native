using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class CollectionRowFactory(
        IMusifyApi api,
        ICollectionActions actions,
        IArtistNames artistNames) : ICollectionViewModelFactory
    {
        public CollectionViewModel CreateAlbum(Album album) => new CollectionViewModel(
            album.Title,
            album.Description,
            album.TrackCount,
            actions,
            album: album,
            cover: CoverSource.Versioned(
                size => api.Albums.GetAlbumCoverUri(album.Id, size),
                album.UpdatedAt,
                album.LargeImageKeyName),
            artistName: artistNames.ArtistNameFor(album.OwnerUserId),
            playlist: null,
            mix: null);

        public CollectionViewModel CreatePlaylist(Playlist playlist, int? trackCount) => new CollectionViewModel(
            playlist.Name,
            playlist.Description,
            trackCount,
            actions,
            playlist: playlist,
            cover: CoverSource.Versioned(
                size => api.Playlists.GetPlaylistCoverUri(playlist.Id, size),
                playlist.UpdatedAt,
                playlist.LargeImageKeyName),
            album: null,
            mix: null,
            artistName: null);

        public IReadOnlyList<CollectionViewModel> ProjectPlaylists(
            IEnumerable<CollectionViewModel> current,
            IEnumerable<PlaylistSummary> summaries)
        {
            var existingById = IndexBy(current, item => item.Playlist?.Id);

            return summaries
                .Select(summary =>
                    existingById.TryGetValue(summary.Playlist.Id, out var existing)
                    && existing.Playlist != null
                    && IsSamePlaylist(existing.Playlist, summary.Playlist)
                    && existing.TrackCount == summary.TrackCount
                        ? existing
                        : CreatePlaylist(summary.Playlist, summary.TrackCount))
                .ToArray();
        }

        public IReadOnlyList<CollectionViewModel> ProjectAlbums(
            IEnumerable<CollectionViewModel> current,
            IEnumerable<Album> albums)
        {
            var existingById = IndexBy(current, item => item.Album?.Id);

            return albums
                .Select(album =>
                    existingById.TryGetValue(album.Id, out var existing)
                    && existing.Album != null
                    && IsSameAlbum(existing.Album, album)
                    && existing.ArtistName == (artistNames.ArtistNameFor(album.OwnerUserId) ?? string.Empty)
                        ? existing
                        : CreateAlbum(album))
                .ToArray();
        }

        static Dictionary<Guid, CollectionViewModel> IndexBy(
            IEnumerable<CollectionViewModel> items,
            Func<CollectionViewModel, Guid?> readId)
        {
            var itemsById = new Dictionary<Guid, CollectionViewModel>();
            foreach (var item in items)
            {
                var id = readId(item);
                if (id.HasValue)
                    itemsById.TryAdd(id.Value, item);
            }

            return itemsById;
        }

        static bool IsSamePlaylist(Playlist left, Playlist right) =>
            ReferenceEquals(left, right)
            || (WithoutLists(left) == WithoutLists(right)
                && left.CoAuthors.SequenceEqual(right.CoAuthors)
                && left.CoverTrackIds.SequenceEqual(right.CoverTrackIds));

        static bool IsSameAlbum(Album left, Album right) =>
            ReferenceEquals(left, right)
            || (left with { CoverTrackIds = right.CoverTrackIds } == right
                && left.CoverTrackIds.SequenceEqual(right.CoverTrackIds));

        static Playlist WithoutLists(Playlist playlist) =>
            playlist with { CoverTrackIds = [], CoAuthors = [], TrackCount = null };
    }
}
