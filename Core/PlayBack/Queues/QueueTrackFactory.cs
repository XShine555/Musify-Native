using Musify.Native.Core.Api;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Queues
{
    // The server describes a queue entry with its title, artist, owner and duration only. Everything else about the
    // track stays unknown instead of being made up.
    public sealed class QueueTrackFactory(IMusifyApi api, LibraryStore store, TrackRowRegistry rows) : IQueueTrackFactory
    {
        public TrackViewModel Create(PlayBackQueueEntry entry, PlayBackTrack track, ITrackActions actions)
        {
            // The queue only holds tracks whose audio is ready, so a queued row can always be played.
            var queued = new Track(
                track.Id,
                track.Title,
                track.Artist,
                TrackAudioStatus.Completed,
                track.DurationSeconds,
                ListensCount: null,
                CreatedAt: null,
                UpdatedAt: null,
                track.ArtistUserId,
                [],
                IsExplicit: false);

            var row = new TrackViewModel(
                queued,
                actions,
                new TrackRowOptions(
                    IsLiked: store.Snapshot.IsLiked(track.Id),
                    Cover: CoverSource.Versioned(
                        size => api.Tracks.GetTrackCoverUri(track.Id, size),
                        updatedAt: null,
                        imageKey: null),
                    QueueEntryId: entry.Id));
            rows.Add(row);

            return row;
        }
    }
}
