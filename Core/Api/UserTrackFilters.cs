using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api
{
    public sealed record UserTrackFilters(string? Search, string? Genre, TrackAudioStatus? AudioStatus)
    {
        public static UserTrackFilters None { get; } = new UserTrackFilters(null, null, null);

        public bool IsActive => Search != null || Genre != null || AudioStatus.HasValue;
    }
}
