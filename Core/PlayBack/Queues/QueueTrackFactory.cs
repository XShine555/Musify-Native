using Musify.Native.Core.Api;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class QueueTrackFactory(IMusifyApi api, LibraryStore store, TrackRowRegistry rows) : IQueueTrackFactory
    {
        public TrackViewModel Create(PlayBackQueueEntry entry, PlayBackTrack track, ITrackActions actions)
        {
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
                    QueueEntryId: entry.Id)
                {
                    QueueSection = entry.EffectiveSection
                });
            rows.Add(row);

            return row;
        }
    }
}
