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

        readonly ILibraryShell _shell;

        readonly List<WeakReference<TrackViewModel>> _trackRows = [];

        public LibraryProjection(IMusifyApi api, ITrackActions trackActions, ICollectionActions collectionActions,
            ILibraryShell shell)
        {
            _api = api;
            _trackActions = trackActions;
            _collectionActions = collectionActions;
            _shell = shell;
        }

        public TrackViewModel CreateTrack(LibrarySnapshot snapshot, Track track, Guid? queueEntryId)
        {
            var row = new TrackViewModel(
                track,
                _trackActions,
                new TrackRowOptions(
                    IsLiked: snapshot.IsLiked(track.Id),
                    CoverUrl: _api.Tracks.GetTrackCoverUri(track.Id, size: CoverSize.Medium).ToString(),
                    QueueEntryId: queueEntryId));
            _trackRows.Add(new WeakReference<TrackViewModel>(row));

            if (_trackRows.Count > 600)
                _trackRows.RemoveAll(reference => !reference.TryGetTarget(out _));

            return row;
        }

        public CollectionViewModel CreateAlbum(Album album) => new CollectionViewModel(
            album.Title,
            album.Description,
            album.TrackCount,
            _collectionActions,
            album: album,
            coverUrl: _api.Albums.GetAlbumCoverUri(album.Id, size: CoverSize.Medium).ToString(),
            artistName: _shell.ArtistForOwner(album.OwnerUserId),
            playlist: null,
            mix: null);

        public CollectionViewModel CreatePlaylist(Playlist playlist, int? count) => new CollectionViewModel(
            playlist.Name,
            playlist.Description,
            count,
            _collectionActions,
            playlist: playlist,
            coverUrl: _api.Playlists.GetPlaylistCoverUri(playlist.Id, size: CoverSize.Medium).ToString(),
            album: null,
            mix: null,
            artistName: null);

        public void ApplyLikeState(LibrarySnapshot snapshot)
        {
            foreach (var reference in _trackRows.ToArray())
            {
                if (reference.TryGetTarget(out var row))
                    row.IsLiked = snapshot.IsLiked(row.Id);
                else
                    _trackRows.Remove(reference);
            }
        }

        public void SetLikeState(Guid trackId, bool isLiked)
        {
            foreach (var reference in _trackRows.ToArray())
            {
                if (!reference.TryGetTarget(out var row))
                {
                    _trackRows.Remove(reference);
                    continue;
                }

                if (row.Id == trackId)
                    row.IsLiked = isLiked;
            }
        }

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
                var artistName = _shell.ArtistForOwner(album.OwnerUserId) ?? string.Empty;

                return existingById.TryGetValue(album.Id, out var existing)
                    && existing.Album != null
                    && SameAlbum(existing.Album, album)
                    && existing.ArtistName == artistName
                        ? existing
                        : CreateAlbum(album);
            }).ToArray();
        }

        // Applies the minimal moves, replaces and adds that turn target into next. The counts of the items still
        // ahead of the cursor tell whether an item can be moved up, so no index scans for items that are not there.
        public static void Reconcile<T>(ObservableCollection<T> target, IReadOnlyList<T> next)
            where T : notnull
        {
            var ahead = new Dictionary<T, int>();
            foreach (var item in target)
                ahead[item] = ahead.GetValueOrDefault(item) + 1;

            for (var index = 0; index < next.Count; index++)
            {
                var item = next[index];
                if (index < target.Count && EqualityComparer<T>.Default.Equals(target[index], item))
                {
                    ahead[item]--;
                    continue;
                }

                if (ahead.GetValueOrDefault(item) > 0)
                {
                    var found = index + 1;
                    while (!EqualityComparer<T>.Default.Equals(target[found], item))
                        found++;

                    target.Move(found, index);
                    ahead[item]--;
                    continue;
                }

                if (index < target.Count)
                {
                    ahead[target[index]]--;
                    target[index] = item;
                }
                else
                {
                    target.Add(item);
                }
            }

            while (target.Count > next.Count)
                target.RemoveAt(target.Count - 1);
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
            && left.Tags.SequenceEqual(right.Tags);

        static bool SamePlaylist(Playlist left, Playlist right) =>
            left.Id == right.Id
            && left.Name == right.Name
            && left.Description == right.Description
            && left.SmallImageKeyName == right.SmallImageKeyName
            && left.MediumImageKeyName == right.MediumImageKeyName
            && left.LargeImageKeyName == right.LargeImageKeyName
            && left.Visibility == right.Visibility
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
