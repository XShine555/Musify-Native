using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminTrack(
        Guid Id,
        string Title,
        string OwnerUserId,
        string OwnerName,
        IReadOnlyList<string> Tags,
        double Duration,
        TrackAudioStatus AudioStatus,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<CoAuthor> CoAuthors);
}
