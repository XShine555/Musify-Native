using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api
{
    public sealed record UserTrackFilters(string? Search, string? Genre, TrackAudioStatus? AudioStatus);
}
