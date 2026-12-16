using Musify.Native.Core.Models.CoAuthors;

namespace Musify.Native.Core.Models.Tracks
{
    public sealed record Track(
        Guid Id,
        string Title,
        string? Artist,
        TrackAudioStatus AudioStatus,
        double Duration,
        int? ListensCount,
        DateTime? CreatedAt,
        DateTime? UpdatedAt,
        string OwnerUserId,
        IReadOnlyList<string> Tags,
        bool IsExplicit)
    {
        readonly IReadOnlyList<CoAuthor>? _coAuthors;

        public IReadOnlyList<CoAuthor> CoAuthors
        {
            get => _coAuthors ?? [];
            init => _coAuthors = value;
        }

        public ResourceRole Role { get; init; }
    }
}
