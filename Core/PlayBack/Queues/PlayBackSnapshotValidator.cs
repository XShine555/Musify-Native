using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack.Queues
{
    public static class PlayBackSnapshotValidator
    {
        public static void Validate(PlayBackSnapshot snapshot)
        {
            if (snapshot.Version < 0
                || snapshot.State == null
                || snapshot.Tracks == null
                || snapshot.State.Items == null
                || snapshot.State.Items.Any(entry => entry == null)
                || snapshot.Tracks.Any(track => track == null))
                throw new InvalidDataException("The playback queue response did not contain a valid snapshot.");

            ValidatePosition(snapshot.State);
            ValidateEntries(snapshot);
        }

        static void ValidatePosition(PlayBackState state)
        {
            if (!double.IsFinite(state.PositionSeconds) || state.PositionSeconds < 0 || state.PositionRevision < 0)
                throw new InvalidDataException("The playback queue response contained an invalid playback position.");
        }

        static void ValidateEntries(PlayBackSnapshot snapshot)
        {
            var items = snapshot.State.Items;
            var entryIds = items.Select(entry => entry.Id).ToHashSet();
            if (entryIds.Count != items.Count)
                throw new InvalidDataException("The playback queue response contained duplicate entry IDs.");

            var currentEntryId = snapshot.State.CurrentEntryId;
            if (currentEntryId.HasValue && !entryIds.Contains(currentEntryId.Value))
                throw new InvalidDataException(
                    "The playback queue response referenced a current entry that is not in the queue.");

            var trackIds = snapshot.Tracks.Select(track => track.Id).ToHashSet();
            if (items.Any(entry => !trackIds.Contains(entry.TrackId)))
                throw new InvalidDataException("The playback queue response omitted track details for a queue entry.");
        }
    }
}
