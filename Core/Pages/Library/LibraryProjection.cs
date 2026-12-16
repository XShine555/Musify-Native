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

        public TrackViewModel CreateTrack(LibrarySnapshot snapshot, Track track, Guid? queueEntryId)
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
                    QueueEntryId: queueEntryId));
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

        public IReadOnlyList<TrackViewModel> ProjectTracks(ObservableCollection<TrackViewModel> current,
            IEnumerable<Track> tracks, LibrarySnapshot snapshot)
        {
            var existing = current.ToDictionary(row => row.Id);

            return tracks.Select(track =>
            {
                if (existing.TryGetValue(track.Id, out var row) && SameTrack(row.Track, track))
                    return row;

                var replacement = CreateTrack(snapshot, track, queueEntryId: null);
                if (existing.TryGetValue(track.Id, out row))
                    replacement.IsAlbumTrackSelected = row.IsAlbumTrackSelected;

                return replacement;
            }).ToArray();
        }

        public CollectionViewModel[] ProjectPlaylists(ObservableCollection<CollectionViewModel> current,
            IEnumerable<PlaylistSummary> summaries)
        {
            var existingById = new Dictionary<Guid, CollectionViewModel>();
            foreach (var item in current)
            {
                if (item.Playlist != null)
                    existingById.TryAdd(item.Playlist.Id, item);
            }

            return summaries.Select(summary =>
                existingById.TryGetValue(summary.Playlist.Id, out var existing)
                && existing.Playlist != null
                && SamePlaylist(existing.Playlist, summary.Playlist)
                && existing.TrackCount == summary.TrackCount
                    ? existing
                    : CreatePlaylist(summary.Playlist, summary.TrackCount)).ToArray();
        }

        public CollectionViewModel[] ProjectAlbums(ObservableCollection<CollectionViewModel> current,
            IEnumerable<Album> albums)
        {
            var existingById = new Dictionary<Guid, CollectionViewModel>();
            foreach (var item in current)
            {
                if (item.Album != null)
                    existingById.TryAdd(item.Album.Id, item);
            }

            return albums.Select(album =>
            {
                var artistName = _artistNames.ArtistNameFor(album.OwnerUserId) ?? string.Empty;

                return existingById.TryGetValue(album.Id, out var existing)
                    && existing.Album != null
                    && SameAlbum(existing.Album, album)
                    && existing.ArtistName == artistName
                        ? existing
                        : CreateAlbum(album);
            }).ToArray();
        }

        static bool SameTrack(Track left, Track right) =>
            left.Id == right.Id
            && left.Title == right.Title
            && left.Artist == right.Artist
            && left.AudioStatus == right.AudioStatus
            && left.Duration == right.Duration
            && left.ListensCount == right.ListensCount
            && left.CreatedAt == right.CreatedAt
            && left.UpdatedAt == right.UpdatedAt
            && left.OwnerUserId == right.OwnerUserId
            && left.IsExplicit == right.IsExplicit
            && left.Role == right.Role
            && left.CoAuthors.SequenceEqual(right.CoAuthors)
            && left.Tags.SequenceEqual(right.Tags);

        static bool SamePlaylist(Playlist left, Playlist right) =>
            left.Id == right.Id
            && left.Name == right.Name
            && left.Description == right.Description
            && left.SmallImageKeyName == right.SmallImageKeyName
            && left.MediumImageKeyName == right.MediumImageKeyName
            && left.LargeImageKeyName == right.LargeImageKeyName
            && left.Visibility == right.Visibility
            && left.Role == right.Role
            && left.CoAuthors.SequenceEqual(right.CoAuthors)
            && left.CreatedAt == right.CreatedAt
            && left.UpdatedAt == right.UpdatedAt
            && left.CoverTrackIds.SequenceEqual(right.CoverTrackIds);

        static bool SameAlbum(Album left, Album right) =>
            left.Id == right.Id
            && left.Title == right.Title
            && left.Description == right.Description
            && left.ReleaseYear == right.ReleaseYear
            && left.OwnerUserId == right.OwnerUserId
            && left.TrackCount == right.TrackCount
            && left.SmallImageKeyName == right.SmallImageKeyName
            && left.MediumImageKeyName == right.MediumImageKeyName
            && left.LargeImageKeyName == right.LargeImageKeyName
            && left.CreatedAt == right.CreatedAt
            && left.UpdatedAt == right.UpdatedAt
            && left.CoverTrackIds.SequenceEqual(right.CoverTrackIds);
    }
}
