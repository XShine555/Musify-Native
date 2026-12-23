using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.State.Library;

namespace Musify.Native.Core.Pages.Library
{
    public static class MixTracks
    {
        public static IReadOnlyList<Track> Resolve(IReadOnlyList<MixItem> items, LibrarySnapshot snapshot)
        {
            var knownTracks = snapshot.OwnedTracks
                .Concat(snapshot.FavoriteTracks)
                .DistinctBy(track => track.Id)
                .ToDictionary(track => track.Id);

            return items.Select(item => knownTracks.GetValueOrDefault(item.TrackId) ?? CreateTrack(item)).ToArray();
        }

        static Track CreateTrack(MixItem item) => new Track(
            item.TrackId,
            item.Title,
            item.Artist,
            TrackAudioStatus.Completed,
            item.DurationSeconds,
            item.ListensCount,
            CreatedAt: null,
            UpdatedAt: null,
            OwnerUserId: string.Empty,
            [],
            IsExplicit: false);
    }
}
