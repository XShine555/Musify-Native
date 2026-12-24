using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Remote
{
    public sealed class QueueRowBuilder(IQueueTrackFactory factory, ITrackActions actions)
    {
        public IReadOnlyList<TrackViewModel> Build(
            PlayBackSnapshot snapshot,
            IReadOnlyList<TrackViewModel> previousRows)
        {
            var tracks = snapshot.Tracks.DistinctBy(track => track.Id).ToDictionary(track => track.Id);
            var reusableRows = previousRows
                .Where(row => row.QueueEntryId.HasValue)
                .DistinctBy(row => row.QueueEntryId)
                .ToDictionary(row => row.QueueEntryId.GetValueOrDefault());

            var rows = new List<TrackViewModel>(snapshot.State.Items.Count);
            foreach (var entry in snapshot.State.Items)
            {
                if (!tracks.TryGetValue(entry.TrackId, out var track))
                    continue;

                var isKept = reusableRows.TryGetValue(entry.Id, out var previous)
                    && IsSameQueueTrack(previous, entry, track);
                rows.Add(isKept && previous != null ? previous : factory.Create(entry, track, actions));
            }

            return rows;
        }

        static bool IsSameQueueTrack(TrackViewModel row, PlayBackQueueEntry entry, PlayBackTrack track) =>
            row.QueueEntryId == entry.Id
            && row.QueueSection == entry.EffectiveSection
            && row.Id == entry.TrackId
            && row.Track.Title == track.Title
            && row.Track.Artist == track.Artist
            && row.Track.Duration == track.DurationSeconds
            && row.Track.OwnerUserId == (track.ArtistUserId ?? string.Empty);
    }
}
