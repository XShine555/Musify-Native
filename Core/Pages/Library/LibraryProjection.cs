using System.Collections.ObjectModel;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class LibraryProjection
    {
        readonly IMusifyApi _api;

        readonly ITrackActions _trackActions;

        readonly ICollectionActions _collectionActions;

        readonly IArtistNames _artistNames;

        readonly TrackRowRegistry _rows;

        public LibraryProjection(
            IMusifyApi api,
            ITrackActions trackActions,
            ICollectionActions collectionActions,
            IArtistNames artistNames,
            TrackRowRegistry rows)
        {
            _api = api;
            _trackActions = trackActions;
            _collectionActions = collectionActions;
            _artistNames = artistNames;
            _rows = rows;
        }

        public TrackViewModel CreateTrack(LibrarySnapshot snapshot, Track track)
        {
            var row = new TrackViewModel(
                track,
                _trackActions,
                new TrackRowOptions(
                    IsLiked: snapshot.IsLiked(track.Id),
                    Cover: CoverSource.Versioned(
                        size => _api.Tracks.GetTrackCoverUri(track.Id, size),
                        track.UpdatedAt,
                        imageKey: null),
                    QueueEntryId: null));
            _rows.Add(row);

            return row;
        }

        public CollectionViewModel CreateAlbum(Album album) => new CollectionViewModel(
            album.Title,
            album.Description,
            album.TrackCount,
            _collectionActions,
            album: album,
            cover: CoverSource.Versioned(
                size => _api.Albums.GetAlbumCoverUri(album.Id, size),
                album.UpdatedAt,
                album.LargeImageKeyName),
            artistName: _artistNames.ArtistNameFor(album.OwnerUserId),
            playlist: null,
            mix: null);

        public CollectionViewModel CreatePlaylist(Playlist playlist, int? count) => new CollectionViewModel(
            playlist.Name,
            playlist.Description,
            count,
            _collectionActions,
            playlist: playlist,
            cover: CoverSource.Versioned(
                size => _api.Playlists.GetPlaylistCoverUri(playlist.Id, size),
                playlist.UpdatedAt,
                playlist.LargeImageKeyName),
            album: null,
            mix: null,
            artistName: null);

        public IReadOnlyList<TrackViewModel> ProjectTracks(
            IEnumerable<TrackViewModel> current,
            IEnumerable<Track> tracks,
            LibrarySnapshot snapshot)
        {
            var existing = current.DistinctBy(row => row.Id).ToDictionary(row => row.Id);

            return tracks
                .DistinctBy(track => track.Id)
                .Select(track => ProjectTrack(existing.GetValueOrDefault(track.Id), track, snapshot))
                .ToArray();
        }

        public CollectionViewModel[] ProjectPlaylists(
            IEnumerable<CollectionViewModel> current,
            IEnumerable<PlaylistSummary> summaries)
        {
            var existingById = IndexBy(current, item => item.Playlist?.Id);

            return summaries
                .Select(summary =>
                    existingById.TryGetValue(summary.Playlist.Id, out var existing)
                    && existing.Playlist != null
                    && SamePlaylist(existing.Playlist, summary.Playlist)
                    && existing.TrackCount == summary.TrackCount
                        ? existing
                        : CreatePlaylist(summary.Playlist, summary.TrackCount))
                .ToArray();
        }

        public CollectionViewModel[] ProjectAlbums(IEnumerable<CollectionViewModel> current, IEnumerable<Album> albums)
        {
            var existingById = IndexBy(current, item => item.Album?.Id);

            return albums
                .Select(album =>
                    existingById.TryGetValue(album.Id, out var existing)
                    && existing.Album != null
                    && SameAlbum(existing.Album, album)
                    && existing.ArtistName == (_artistNames.ArtistNameFor(album.OwnerUserId) ?? string.Empty)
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

        TrackViewModel ProjectTrack(TrackViewModel? existing, Track track, LibrarySnapshot snapshot)
        {
            if (existing != null && SameTrack(existing.Track, track))
                return existing;

            var row = CreateTrack(snapshot, track);
            row.IsAlbumTrackSelected = existing?.IsAlbumTrackSelected == true;

            return row;
        }

        static bool SameTrack(Track left, Track right) =>
            ReferenceEquals(left, right)
            || (WithoutLists(left) == WithoutLists(right)
                && left.CoAuthors.SequenceEqual(right.CoAuthors)
                && left.Tags.SequenceEqual(right.Tags));

        static bool SamePlaylist(Playlist left, Playlist right) =>
            ReferenceEquals(left, right)
            || (WithoutLists(left) == WithoutLists(right)
                && left.CoAuthors.SequenceEqual(right.CoAuthors)
                && left.CoverTrackIds.SequenceEqual(right.CoverTrackIds));

        static bool SameAlbum(Album left, Album right) =>
            ReferenceEquals(left, right)
            || (left with { CoverTrackIds = right.CoverTrackIds } == right
                && left.CoverTrackIds.SequenceEqual(right.CoverTrackIds));

        static Track WithoutLists(Track track) => track with { Tags = [], CoAuthors = [] };

        static Playlist WithoutLists(Playlist playlist) =>
            playlist with { CoverTrackIds = [], CoAuthors = [], TrackCount = null };
    }
}
