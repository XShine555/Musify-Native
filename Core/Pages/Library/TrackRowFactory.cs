using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class TrackRowFactory(
        IMusifyApi api,
        LibraryStore store,
        ITrackActions actions,
        TrackRowRegistry rows) : ITrackViewModelFactory
    {
        public TrackViewModel CreateTrack(Track track) => CreateTrack(track, store.Snapshot);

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

        TrackViewModel CreateTrack(Track track, LibrarySnapshot snapshot)
        {
            var row = new TrackViewModel(
                track,
                actions,
                new TrackRowOptions(
                    IsLiked: snapshot.IsLiked(track.Id),
                    Cover: CoverSource.Versioned(
                        size => api.Tracks.GetTrackCoverUri(track.Id, size),
                        track.UpdatedAt,
                        imageKey: null),
                    QueueEntryId: null));
            rows.Add(row);

            return row;
        }

        TrackViewModel ProjectTrack(TrackViewModel? existing, Track track, LibrarySnapshot snapshot)
        {
            if (existing != null && IsSameTrack(existing.Track, track))
                return existing;

            var row = CreateTrack(track, snapshot);
            row.IsAlbumTrackSelected = existing?.IsAlbumTrackSelected == true;

            return row;
        }

        static bool IsSameTrack(Track left, Track right) =>
            ReferenceEquals(left, right)
            || (WithoutLists(left) == WithoutLists(right)
                && left.CoAuthors.SequenceEqual(right.CoAuthors)
                && left.Tags.SequenceEqual(right.Tags));

        static Track WithoutLists(Track track) => track with { Tags = [], CoAuthors = [] };
    }
}
